using Car.Domain.Notifications;

namespace Car.Web.Notifications;

public sealed class NotificationRecipientRouter
{
    private readonly bool isProduction;
    private readonly string? testMailboxRedirect;
    private readonly string? testTeamsChannel;
    private readonly string? productionTeamsChannel;

    public NotificationRecipientRouter(IConfiguration configuration, IHostEnvironment environment)
    {
        isProduction = environment.IsProduction();
        testMailboxRedirect = configuration["Notifications:TestMailboxRedirect"];
        testTeamsChannel = configuration["Notifications:TestTeamsChannel"];
        productionTeamsChannel = configuration["Notifications:TeamsChannel"];

        if (!isProduction
            && (string.IsNullOrWhiteSpace(testMailboxRedirect)
                || string.IsNullOrWhiteSpace(testTeamsChannel)))
        {
            throw new InvalidOperationException(
                "Non-production requires Notifications:TestMailboxRedirect and Notifications:TestTeamsChannel.");
        }
    }

    public string EmailRecipient(string serverManagedEmail) =>
        isProduction
            ? serverManagedEmail
            : testMailboxRedirect!;

    public string TeamsChannel(string recipientKey)
    {
        if (!string.Equals(
                recipientKey,
                NotificationRules.TeamsChannelRecipientKey,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The Teams outbox recipient is invalid.");
        }

        var channel = isProduction ? productionTeamsChannel : testTeamsChannel;
        return !string.IsNullOrWhiteSpace(channel)
            ? channel
            : throw new InvalidOperationException("Notifications:TeamsChannel is required in production.");
    }
}
