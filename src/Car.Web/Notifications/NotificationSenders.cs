using Car.Domain.Notifications;

namespace Car.Web.Notifications;

public interface IEmailSender
{
    Task SendAsync(string recipientEmail, CarNotificationPayload payload, CancellationToken cancellationToken);
}

public interface ITeamsNotifier
{
    Task SendAsync(
        string channel,
        string eventType,
        IReadOnlyList<CarNotificationPayload> payloads,
        CancellationToken cancellationToken);
}

public sealed class NotificationTransportNotConfiguredException(string message)
    : InvalidOperationException(message);
