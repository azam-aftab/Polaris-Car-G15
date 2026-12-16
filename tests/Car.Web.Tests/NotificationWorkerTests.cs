using Car.Web.Notifications;
using Car.Domain.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Car.Web.Tests;

public sealed class NotificationWorkerTests
{
    [Fact]
    public void RetryDelay_UsesExponentialBackoffAndSixHourCap()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), OutboxDispatcher.RetryDelay(1));
        Assert.Equal(TimeSpan.FromSeconds(60), OutboxDispatcher.RetryDelay(2));
        Assert.Equal(TimeSpan.FromHours(6), OutboxDispatcher.RetryDelay(20));
    }

    [Fact]
    public void NextRunAtSevenLocal_ReturnsNextSevenAm()
    {
        var timezone = TimeZoneInfo.Utc;

        var next = ReminderJob.NextRunAtSevenLocal(
            new DateTimeOffset(2026, 6, 17, 6, 59, 0, TimeSpan.Zero),
            timezone);

        Assert.Equal(new DateTimeOffset(2026, 6, 17, 7, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void NextRunAtSevenLocal_AfterSevenReturnsTomorrow()
    {
        var timezone = TimeZoneInfo.Utc;

        var next = ReminderJob.NextRunAtSevenLocal(
            new DateTimeOffset(2026, 6, 17, 7, 0, 1, TimeSpan.Zero),
            timezone);

        Assert.Equal(new DateTimeOffset(2026, 6, 18, 7, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void NonProductionRouter_OverridesEmailAndTeamsDestinations()
    {
        var router = new NotificationRecipientRouter(
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Notifications:TestMailboxRedirect"] = "test@example.test",
                ["Notifications:TestTeamsChannel"] = "test-channel"
            }).Build(),
            new TestHostEnvironment { EnvironmentName = Environments.Development });

        Assert.Equal("test@example.test", router.EmailRecipient("user@acme.test"));
        Assert.Equal("test-channel", router.TeamsChannel(NotificationRules.TeamsChannelRecipientKey));
    }

    [Fact]
    public void NonProductionRouter_RequiresBothRedirects()
    {
        var configuration = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new NotificationRecipientRouter(
            configuration,
            new TestHostEnvironment { EnvironmentName = Environments.Development }));
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Car.Web.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
