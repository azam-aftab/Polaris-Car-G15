using System.Security.Claims;
using System.Text.Encodings.Web;
using Car.Domain.Entities;
using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Car.Web.Notifications;
using Car.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Car.Tests;

public sealed class IntegrationTestFactory : WebApplicationFactory<Program>
{
    public const string InitiatorId = "initiator@acme.test";
    public const string OwnerId = "owner@acme.test";
    public const string ApproverId = "approver@acme.test";

    private readonly string databaseName = $"CarIntegrationTests-{Guid.NewGuid():N}";
    private readonly string signingKey = Convert.ToBase64String(
        System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    private readonly string attachmentRoot = Path.Combine(
        Path.GetTempPath(),
        "PolarisCarIntegrationTests",
        Guid.NewGuid().ToString("N"));

    public IntegrationTestFactory()
    {
        Clock = new TestTimeProvider(
            new DateTimeOffset(2026, 12, 8, 15, 0, 0, TimeSpan.Zero),
            TimeZoneInfo.Utc);
    }

    public TestTimeProvider Clock { get; }
    public FakeEmailSender EmailSender { get; } = new();
    public FakeTeamsNotifier TeamsNotifier { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var testConfiguration = new Dictionary<string, string?>
        {
            ["ConnectionStrings:CarDatabase"] = "Server=(localdb)\\MSSQLLocalDB;Database=unused",
            ["Jwt:SigningKey"] = signingKey,
            ["AttachmentStorage:RootPath"] = attachmentRoot,
            ["Notifications:TestMailboxRedirect"] = "car-test-mailbox@acme.test",
            ["Notifications:TestTeamsChannel"] = "car-test-channel",
            ["Notifications:TeamsChannel"] = "unused-production-channel",
            ["Car:BaseUrl"] = "http://localhost:5146"
        };
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(testConfiguration));
        builder.UseSetting("Jwt:SigningKey", signingKey);
        builder.UseSetting("AttachmentStorage:RootPath", attachmentRoot);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<CarDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CarDbContext>>();
            services.AddDbContext<CarDbContext>(options =>
                options.UseInMemoryDatabase(databaseName)
                    .ConfigureWarnings(warnings =>
                        warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = HeaderTestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = HeaderTestAuthenticationHandler.SchemeName;
                options.DefaultForbidScheme = HeaderTestAuthenticationHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, HeaderTestAuthenticationHandler>(
                    HeaderTestAuthenticationHandler.SchemeName,
                _ => { });

            services.AddSingleton<IEmailSender>(EmailSender);
            services.AddSingleton<ITeamsNotifier>(TeamsNotifier);
            services.AddSingleton<OutboxDispatcher>();
        });
    }

    public HttpClient CreateAuthenticatedClient(string userId, params string[] roles)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", userId);
        if (roles.Length > 0)
        {
            client.DefaultRequestHeaders.Add("X-Test-Roles", string.Join(',', roles));
        }

        return client;
    }

    public async Task SeedAsync(
        IEnumerable<CorrectiveAction> cars,
        IEnumerable<CarAttachment>? attachments = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CarDbContext>();
        await dbContext.Database.EnsureCreatedAsync();

        dbContext.Users.AddRange(
            new CarUser
            {
                Id = InitiatorId,
                UserName = "initiator",
                DisplayName = "Test Initiator",
                Email = "initiator@acme.test"
            },
            new CarUser
            {
                Id = OwnerId,
                UserName = "owner",
                DisplayName = "Test Owner",
                Email = "owner@acme.test"
            },
            new CarUser
            {
                Id = ApproverId,
                UserName = "approver",
                DisplayName = "Test Approver",
                Email = "approver@acme.test"
            });
        dbContext.UserRoles.AddRange(
            new CarUserRole { UserId = InitiatorId, Role = "Car.Initiator" },
            new CarUserRole { UserId = OwnerId, Role = "Car.Owner" },
            new CarUserRole { UserId = ApproverId, Role = "Car.Approver" });

        foreach (var car in cars)
        {
            dbContext.CorrectiveActions.Add(car);
            dbContext.CarHistory.Add(new CarHistory
            {
                CarId = car.Id,
                Timestamp = car.CreatedAt,
                UserId = car.InitiatorId ?? InitiatorId,
                Action = "SeedImport",
                ToStatus = car.Status
            });
        }

        if (attachments is not null)
        {
            foreach (var attachment in attachments)
            {
                dbContext.CarAttachments.Add(attachment);
                dbContext.CarHistory.Add(new CarHistory
                {
                    CarId = attachment.CarId,
                    Timestamp = attachment.UploadedAt,
                    UserId = attachment.UploadedBy,
                    Action = "AttachmentAdded",
                    Field = "Attachment",
                    NewValue = attachment.FileName
                });
            }
        }

        await dbContext.SaveChangesAsync();
    }

    public CorrectiveAction CreateCar(
        CarStatus status = CarStatus.Draft,
        CarSeverity severity = CarSeverity.High,
        DateOnly? dueDate = null,
        string? description = null)
    {
        return new CorrectiveAction
        {
            Id = Guid.NewGuid(),
            Number = $"CAR-2026-{Random.Shared.Next(1000, 9999)}",
            Title = "Synthetic inspection finding",
            Description = description ?? "Synthetic description must not enter notification payloads.",
            Source = CarSource.InternalAudit,
            Severity = severity,
            Plant = "Acme Plant",
            Line = "Line 1",
            PartNumber = "ACME-TEST-1",
            InitiatorId = InitiatorId,
            OwnerId = OwnerId,
            ApproverId = ApproverId,
            DueDate = dueDate ?? DateOnly.FromDateTime(Clock.GetLocalNow().DateTime).AddDays(10),
            Status = status,
            CreatedAt = Clock.GetUtcNow().AddMinutes(-1)
        };
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(attachmentRoot))
        {
            Directory.Delete(attachmentRoot, recursive: true);
        }
    }
}

public sealed class TestTimeProvider(DateTimeOffset utcNow, TimeZoneInfo timeZone) : TimeProvider
{
    private DateTimeOffset currentTime = utcNow;

    public override DateTimeOffset GetUtcNow() => currentTime;
    public override TimeZoneInfo LocalTimeZone => timeZone;

    public void Advance(TimeSpan amount) => currentTime = currentTime.Add(amount);
}

public sealed class FakeEmailSender : IEmailSender
{
    public List<(string Recipient, Car.Domain.Notifications.CarNotificationPayload Payload)> Attempts { get; } = [];
    public int FailNext { get; set; }

    public Task SendAsync(
        string recipientEmail,
        Car.Domain.Notifications.CarNotificationPayload payload,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Attempts.Add((recipientEmail, payload));
        if (FailNext > 0)
        {
            FailNext--;
            throw new InvalidOperationException("Synthetic test transport failure.");
        }

        return Task.CompletedTask;
    }
}

public sealed class FakeTeamsNotifier : ITeamsNotifier
{
    public List<(string Channel, string EventType, IReadOnlyList<Car.Domain.Notifications.CarNotificationPayload> Payloads)> Attempts { get; } = [];
    public int FailNext { get; set; }

    public Task SendAsync(
        string channel,
        string eventType,
        IReadOnlyList<Car.Domain.Notifications.CarNotificationPayload> payloads,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Attempts.Add((channel, eventType, payloads));
        if (FailNext > 0)
        {
            FailNext--;
            throw new InvalidOperationException("Synthetic test transport failure.");
        }

        return Task.CompletedTask;
    }
}

public sealed class HeaderTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "IntegrationTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var userId = Request.Headers["X-Test-User"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim>
        {
            new("sub", userId),
            new(ClaimTypes.Name, userId)
        };
        claims.AddRange(
            (Request.Headers["X-Test-Roles"].FirstOrDefault() ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(role => new Claim("role", role)));

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, "role");
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
