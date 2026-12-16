using System.Text.Json;
using System.Text.Json.Serialization;
using Car.Domain.Entities;
using Car.Domain.Notifications;
using Car.Infrastructure.Persistence;
using Car.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace Car.Web.Notifications;

public sealed class OutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    NotificationRecipientRouter recipientRouter,
    TimeProvider timeProvider,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    private const int MaxAttempts = 8;
    private const int BatchSize = 25;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);
    private static readonly JsonSerializerOptions PayloadJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Notification outbox polling failed.");
            }

            try
            {
                await Task.Delay(PollInterval, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    public async Task DispatchDueAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CarDbContext>();
        var now = timeProvider.GetUtcNow();
        var dueNotifications = await dbContext.NotificationOutbox
            .Where(notification => notification.SentAt == null
                && notification.Attempts < MaxAttempts
                && notification.NextAttemptAt <= now)
            .OrderBy(notification => notification.NextAttemptAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var notification in dueNotifications)
        {
            await DispatchOneAsync(scope.ServiceProvider, dbContext, notification, cancellationToken);
        }
    }

    public static TimeSpan RetryDelay(int failedAttempt)
    {
        var exponent = Math.Clamp(failedAttempt - 1, 0, 20);
        var seconds = Math.Min(30 * Math.Pow(2, exponent), TimeSpan.FromHours(6).TotalSeconds);
        return TimeSpan.FromSeconds(seconds);
    }

    private async Task DispatchOneAsync(
        IServiceProvider services,
        CarDbContext dbContext,
        NotificationOutbox notification,
        CancellationToken cancellationToken)
    {
        notification.Attempts++;
        notification.NextAttemptAt = timeProvider.GetUtcNow().Add(RetryDelay(notification.Attempts));
        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            switch (notification.Channel)
            {
                case NotificationChannel.Email:
                    var emailSender = services.GetService<IEmailSender>()
                        ?? throw new NotificationTransportNotConfiguredException(
                            "No IEmailSender provider is registered.");
                    var email = await ResolveEmailAsync(dbContext, notification.Recipient, cancellationToken);
                    var emailRecipient = recipientRouter.EmailRecipient(email);
                    await emailSender.SendAsync(
                        emailRecipient,
                        DeserializeSinglePayload(notification.PayloadJson),
                        cancellationToken);
                    break;

                case NotificationChannel.Teams:
                    var teamsNotifier = services.GetService<ITeamsNotifier>()
                        ?? throw new NotificationTransportNotConfiguredException(
                            "No ITeamsNotifier provider is registered.");
                    if (!string.Equals(
                            notification.Recipient,
                            NotificationRules.TeamsChannelRecipientKey,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("The Teams outbox recipient is invalid.");
                    }

                    var channel = recipientRouter.TeamsChannel(notification.Recipient);
                    var payloads = notification.EventType == NotificationEventTypes.OverdueDigest
                        ? DeserializePayloadList(notification.PayloadJson)
                        : [DeserializeSinglePayload(notification.PayloadJson)];
                    await teamsNotifier.SendAsync(
                        channel,
                        notification.EventType,
                        payloads,
                        cancellationToken);
                    break;

                default:
                    throw new InvalidOperationException(
                        $"Notification channel '{notification.Channel}' is not supported.");
            }

            notification.SentAt = timeProvider.GetUtcNow();
            notification.LastError = null;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            notification.LastError = exception.GetType().Name;
            if (notification.Attempts >= MaxAttempts)
            {
                logger.LogCritical(
                    exception,
                    "Notification {NotificationId} exhausted {MaxAttempts} delivery attempts.",
                    notification.Id,
                    MaxAttempts);
            }
            else
            {
                notification.NextAttemptAt = timeProvider.GetUtcNow()
                    .Add(RetryDelay(notification.Attempts));
                logger.LogWarning(
                    exception,
                    "Notification {NotificationId} delivery failed on attempt {Attempt}.",
                    notification.Id,
                    notification.Attempts);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task<string> ResolveEmailAsync(
        CarDbContext dbContext,
        string userId,
        CancellationToken cancellationToken)
    {
        var email = await dbContext.Users.AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.Email)
            .SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new InvalidOperationException("The notification recipient has no server-managed email address.");
        }

        return email;
    }

    private static CarNotificationPayload DeserializeSinglePayload(string json) =>
        JsonSerializer.Deserialize<CarNotificationPayload>(json, PayloadJsonOptions)
        ?? throw new InvalidDataException("Notification payload is empty.");

    private static IReadOnlyList<CarNotificationPayload> DeserializePayloadList(string json) =>
        JsonSerializer.Deserialize<List<CarNotificationPayload>>(json, PayloadJsonOptions)
        ?? throw new InvalidDataException("Overdue digest payload is empty.");

}
