using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Car.Domain.Notifications;
using Car.Domain.Workflow;
using Car.Infrastructure.Attachments;
using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Car.Infrastructure.Seed;
using Car.Web.Endpoints;
using Car.Web.Middleware;
using Car.Web.Notifications;
using Car.Web.OpenApi;
using Car.Web.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("CarDatabase")
    ?? throw new InvalidOperationException("ConnectionStrings:CarDatabase must be configured.");
var configuredAttachmentRoot = builder.Configuration["AttachmentStorage:RootPath"];
var localDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
if (string.IsNullOrWhiteSpace(configuredAttachmentRoot) && string.IsNullOrWhiteSpace(localDataPath))
{
    throw new InvalidOperationException("A private attachment storage path could not be determined.");
}

var attachmentRoot = Path.GetFullPath(
    configuredAttachmentRoot ?? Path.Combine(localDataPath, "Polaris", "Car", "Attachments"),
    builder.Environment.ContentRootPath);
var webRoot = Path.GetFullPath(
    builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot"));
var attachmentStore = new LocalAttachmentStore(attachmentRoot, webRoot);
var signingKey = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException(
        "Jwt:SigningKey is required. Set it with dotnet user-secrets; signing keys are never source-controlled.");
var signingKeyBytes = Encoding.UTF8.GetBytes(signingKey);
if (signingKeyBytes.Length < 32)
{
    throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 UTF-8 bytes.");
}

builder.Services.AddDbContext<CarDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddSingleton<IJwtTokenIssuer>(new JwtTokenService(signingKeyBytes, TimeProvider.System));
builder.Services.AddScoped<IPasswordHasher<CarUser>, PasswordHasher<CarUser>>();
builder.Services.AddScoped<ILocalAuthenticationService, LocalAuthenticationService>();
builder.Services.AddScoped<ILocalUserBootstrapper, LocalUserBootstrapper>();
builder.Services.AddScoped<CsvSeedImporter>();
builder.Services.AddScoped<ICarService, CarService>();
builder.Services.AddScoped<IUserDirectoryService, UserDirectoryService>();
builder.Services.AddSingleton<IAttachmentStore>(attachmentStore);
builder.Services.AddScoped<IAttachmentService, AttachmentService>();
builder.Services.AddSingleton<NotificationRules>();
builder.Services.AddSingleton<NotificationRecipientRouter>();
builder.Services.AddScoped<ReminderProcessor>();
builder.Services.AddSingleton<CarWorkflow>();
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<OutboxDispatcher>();
    builder.Services.AddHostedService<ReminderJob>();
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = JwtTokenService.Issuer,
            ValidateAudience = true,
            ValidAudience = JwtTokenService.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(signingKeyBytes),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAssertion(context =>
            context.Resource is HttpContext httpContext
            && (!httpContext.Request.Path.StartsWithSegments("/api")
                || context.User.Identity?.IsAuthenticated == true))
        .Build();
    options.AddPolicy("CarRole", policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(context =>
            context.User.HasClaim("role", "Car.Initiator")
            || context.User.HasClaim("role", "Car.Owner")
            || context.User.HasClaim("role", "Car.Approver")));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<CarApiExceptionHandler>();
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi("v1", options =>
    options.AddDocumentTransformer<BearerSecurityDocumentTransformer>());

var app = builder.Build();

if (args.Contains("--import-seed", StringComparer.Ordinal))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("--import-seed is available only in the Development environment.");
    }

    var csvPath = FindSeedCsvPath(app.Environment.ContentRootPath);
    await using var scope = app.Services.CreateAsyncScope();
    var summary = await scope.ServiceProvider
        .GetRequiredService<CsvSeedImporter>()
        .ImportAsync(csvPath, CancellationToken.None);

    Console.WriteLine(
        $"Seed import complete: inserted={summary.Inserted}, skipped={summary.Skipped}, conflicts={summary.Conflicts.Count}.");
    foreach (var conflict in summary.Conflicts)
    {
        Console.Error.WriteLine($"CONFLICT: {conflict}");
    }

    if (summary.Conflicts.Count > 0)
    {
        Environment.ExitCode = 1;
    }

    return;
}

if (args.Contains("--provision-local-user", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider
        .GetRequiredService<ILocalUserBootstrapper>()
        .ProvisionAsync(CancellationToken.None);
    Console.WriteLine("Local bootstrap account provisioned.");
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUi(settings =>
    {
        settings.Path = "/swagger";
        settings.DocumentPath = "/openapi/v1.json";
        settings.DocumentTitle = "CAR API";
    });
}

app.MapAuthEndpoints();
app.MapCarEndpoints();
app.MapAttachmentEndpoints();
app.MapFallback(async context =>
{
    var path = context.Request.Path;
    if (path.StartsWithSegments("/api")
        || path.StartsWithSegments("/auth")
        || path.StartsWithSegments("/openapi"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await context.Response.SendFileAsync(
        Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html"));
});

app.Run();

static string FindSeedCsvPath(string contentRootPath)
{
    for (var directory = new DirectoryInfo(contentRootPath);
         directory is not null;
         directory = directory.Parent)
    {
        var candidate = Path.Combine(directory.FullName, "data", "car-seed.csv");
        if (File.Exists(candidate))
        {
            return candidate;
        }
    }

    throw new FileNotFoundException(
        "Could not locate data/car-seed.csv from the Car.Web content root.",
        Path.Combine(contentRootPath, "data", "car-seed.csv"));
}

public partial class Program;

