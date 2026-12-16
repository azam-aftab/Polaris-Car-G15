using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Car.Domain.Entities;
using Car.Domain.Notifications;
using Car.Infrastructure.Persistence;
using Car.Web.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Car.Tests;

public sealed class NotificationTests
{
    [Fact]
    public async Task OverdueReminder_UsesFakeClockDeduplicatesAndExcludesLongText()
    {
        using var factory = new IntegrationTestFactory();
        var today = DateOnly.FromDateTime(factory.Clock.GetLocalNow().DateTime);
        const string privateDescription = "PRIVATE-DESCRIPTION-SHOULD-NOT-LEAK";
        const string privateRootCause = "PRIVATE-ROOT-CAUSE-SHOULD-NOT-LEAK";
        var car = factory.CreateCar(
            CarStatus.Open,
            CarSeverity.High,
            today.AddDays(-1),
            privateDescription);
        car.RootCause = privateRootCause;
        car.CorrectiveActionPlan = "PRIVATE-ACTION-PLAN-SHOULD-NOT-LEAK";
        car.VerificationNotes = "PRIVATE-VERIFICATION-SHOULD-NOT-LEAK";
        await factory.SeedAsync([car]);

        await EnqueueRemindersAsync(factory, today);
        await EnqueueRemindersAsync(factory, today);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CarDbContext>();
        var outbox = await dbContext.NotificationOutbox.AsNoTracking().ToListAsync();
        Assert.Equal(3, outbox.Count);
        Assert.Equal(3, outbox.Select(notification => notification.DedupKey).Distinct().Count());
        Assert.Equal(2, outbox.Count(notification => notification.Channel == NotificationChannel.Email));
        Assert.Single(outbox, notification => notification.Channel == NotificationChannel.Teams);
        Assert.Contains(outbox, notification =>
            notification.EventType == NotificationEventTypes.OverdueReminder
            && notification.Recipient == IntegrationTestFactory.OwnerId);
        Assert.Contains(outbox, notification =>
            notification.EventType == NotificationEventTypes.OverdueReminder
            && notification.Recipient == IntegrationTestFactory.ApproverId);
        Assert.Contains(outbox, notification =>
            notification.EventType == NotificationEventTypes.OverdueDigest
            && notification.Recipient == NotificationRules.TeamsChannelRecipientKey);

        var allowedFields = new[]
        {
            "number", "title", "severity", "status", "dueDate", "whatChanged", "link"
        };
        foreach (var notification in outbox)
        {
            Assert.DoesNotContain(privateDescription, notification.PayloadJson, StringComparison.Ordinal);
            Assert.DoesNotContain(privateRootCause, notification.PayloadJson, StringComparison.Ordinal);
            Assert.DoesNotContain("PRIVATE-ACTION-PLAN-SHOULD-NOT-LEAK", notification.PayloadJson, StringComparison.Ordinal);
            Assert.DoesNotContain("PRIVATE-VERIFICATION-SHOULD-NOT-LEAK", notification.PayloadJson, StringComparison.Ordinal);

            using var document = JsonDocument.Parse(notification.PayloadJson);
            var payloads = document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().ToArray()
                : [document.RootElement];
            foreach (var payload in payloads)
            {
                var actualFields = payload.EnumerateObject()
                    .Select(property => property.Name)
                    .OrderBy(field => field, StringComparer.Ordinal)
                    .ToArray();
                Assert.Equal(allowedFields.OrderBy(field => field, StringComparer.Ordinal), actualFields);
            }
        }

        Assert.Empty(factory.EmailSender.Attempts);
        Assert.Empty(factory.TeamsNotifier.Attempts);
    }

    [Fact]
    public async Task TransitionSucceedsWhenSendersFailThenRetriesThroughNonProductionRedirect()
    {
        using var factory = new IntegrationTestFactory();
        var car = factory.CreateCar(
            CarStatus.Draft,
            CarSeverity.High,
            DateOnly.FromDateTime(factory.Clock.GetLocalNow().DateTime).AddDays(5),
            "PRIVATE-DESCRIPTION-SHOULD-NOT-LEAK");
        car.RootCause = "PRIVATE-ROOT-CAUSE-SHOULD-NOT-LEAK";
        factory.EmailSender.FailNext = 2;
        factory.TeamsNotifier.FailNext = 1;
        await factory.SeedAsync([car]);
        using var client = factory.CreateAuthenticatedClient(
            IntegrationTestFactory.InitiatorId,
            "Car.Initiator");

        using var response = await client.PostAsJsonAsync(
            $"/api/v1/cars/{car.Id:D}/transitions",
            new { toStatus = "Open", comment = (string?)null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changedCar = await response.Content.ReadFromJsonAsync<CarStatusResponse>();
        Assert.Equal("Open", changedCar?.Status);
        Assert.Empty(factory.EmailSender.Attempts);
        Assert.Empty(factory.TeamsNotifier.Attempts);

        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CarDbContext>();
            var payloads = await dbContext.NotificationOutbox.AsNoTracking()
                .Where(notification => notification.CarId == car.Id)
                .ToListAsync();
            Assert.Equal(3, payloads.Count);
            Assert.All(payloads, payload =>
            {
                Assert.DoesNotContain("PRIVATE-DESCRIPTION-SHOULD-NOT-LEAK", payload.PayloadJson, StringComparison.Ordinal);
                Assert.DoesNotContain("PRIVATE-ROOT-CAUSE-SHOULD-NOT-LEAK", payload.PayloadJson, StringComparison.Ordinal);
            });
        }

        var dispatcher = factory.Services.GetRequiredService<OutboxDispatcher>();
        await dispatcher.DispatchDueAsync(CancellationToken.None);

        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CarDbContext>();
            var failedAttemptRows = await dbContext.NotificationOutbox.AsNoTracking()
                .Where(notification => notification.CarId == car.Id)
                .ToListAsync();
            Assert.All(failedAttemptRows, notification => Assert.Equal(1, notification.Attempts));
            Assert.Equal(3, failedAttemptRows.Count(notification => notification.SentAt is null));
        }

        factory.Clock.Advance(TimeSpan.FromSeconds(30));
        await dispatcher.DispatchDueAsync(CancellationToken.None);

        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CarDbContext>();
            var deliveredRows = await dbContext.NotificationOutbox.AsNoTracking()
                .Where(notification => notification.CarId == car.Id)
                .ToListAsync();
            Assert.All(deliveredRows, notification =>
            {
                Assert.Equal(2, notification.Attempts);
                Assert.NotNull(notification.SentAt);
            });
        }

        Assert.Equal(4, factory.EmailSender.Attempts.Count);
        Assert.All(factory.EmailSender.Attempts, attempt =>
            Assert.Equal("car-test-mailbox@acme.test", attempt.Recipient));
        Assert.Equal(2, factory.TeamsNotifier.Attempts.Count);
        Assert.All(factory.TeamsNotifier.Attempts, attempt =>
            Assert.Equal("car-test-channel", attempt.Channel));
    }

    private static async Task EnqueueRemindersAsync(IntegrationTestFactory factory, DateOnly today)
    {
        using var scope = factory.Services.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<ReminderProcessor>();
        await processor.EnqueueForDateAsync(today, CancellationToken.None);
    }

    private sealed record CarStatusResponse(string Status);
}
