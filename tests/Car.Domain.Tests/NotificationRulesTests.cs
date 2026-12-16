using System.Text.Json;
using Car.Domain.Entities;
using Car.Domain.Notifications;

namespace Car.Domain.Tests;

public sealed class NotificationRulesTests
{
    private readonly NotificationRules rules = new();
    private readonly CorrectiveAction car = new()
    {
        Id = Guid.Parse("dfbb571e-9b67-4a14-9c2a-a5925a626bf4"),
        Number = "CAR-2026-0021",
        Title = "Synthetic title",
        Description = "Must not enter notification payload",
        Severity = CarSeverity.High,
        Status = CarStatus.Verification,
        InitiatorId = "initiator-1",
        OwnerId = "owner-1",
        ApproverId = "approver-1",
        DueDate = new DateOnly(2026, 12, 12),
        RootCause = "Must not enter notification payload"
    };

    [Theory]
    [MemberData(nameof(TransitionCases))]
    public void ForTransition_MapsDefinedTransitionsToRecipients(
        CarStatus from,
        CarStatus to,
        string eventType,
        string[] emailRecipients,
        bool includesTeams)
    {
        var targets = rules.ForTransition(car, from, to, Guid.NewGuid());

        Assert.Equal(emailRecipients.Order(), targets
            .Where(target => target.Channel == NotificationChannel.Email)
            .Select(target => target.RecipientKey)
            .Order());
        Assert.Equal(includesTeams, targets.Any(target => target.Channel == NotificationChannel.Teams));
        Assert.All(targets, target => Assert.Equal(eventType, target.EventType));
        Assert.Equal(targets.Count, targets.Select(target => target.DedupKey).Distinct().Count());
    }

    public static IEnumerable<object[]> TransitionCases()
    {
        yield return
        [
            CarStatus.Draft, CarStatus.Open, NotificationEventTypes.CarOpened,
            new[] { "owner-1", "approver-1" }, true
        ];
        yield return
        [
            CarStatus.CorrectiveAction, CarStatus.Verification,
            NotificationEventTypes.SentToVerification, new[] { "approver-1" }, false
        ];
        yield return
        [
            CarStatus.Verification, CarStatus.Closed, NotificationEventTypes.CarClosed,
            new[] { "initiator-1", "owner-1" }, true
        ];
        yield return
        [
            CarStatus.Verification, CarStatus.CorrectiveAction,
            NotificationEventTypes.CarRejected, new[] { "owner-1" }, false
        ];
        yield return
        [
            CarStatus.Open, CarStatus.Cancelled, NotificationEventTypes.CarCancelled,
            new[] { "initiator-1", "owner-1" }, true
        ];
    }

    [Fact]
    public void ForOwnerReassignment_NotifiesOnlyTheNewOwnerForAnActualReassignment()
    {
        var eventId = Guid.NewGuid();

        var initialAssignment = rules.ForOwnerReassignment(car.Id, null, "owner-2", eventId);
        var unchanged = rules.ForOwnerReassignment(car.Id, "owner-1", "owner-1", eventId);
        var reassigned = rules.ForOwnerReassignment(car.Id, "owner-1", "owner-2", eventId);

        Assert.Empty(initialAssignment);
        Assert.Empty(unchanged);
        var target = Assert.Single(reassigned);
        Assert.Equal(NotificationEventTypes.OwnerReassigned, target.EventType);
        Assert.Equal(NotificationChannel.Email, target.Channel);
        Assert.Equal("owner-2", target.RecipientKey);
    }

    [Fact]
    public void ForOverdue_IncludesApproverOnlyForHighOrCriticalCars()
    {
        var highSeverityRecipients = rules.ForOverdue(car, new DateOnly(2026, 12, 9))
            .Select(target => target.RecipientKey)
            .Order()
            .ToArray();
        car.Severity = CarSeverity.Medium;
        var normalSeverityRecipients = rules.ForOverdue(car, new DateOnly(2026, 12, 9))
            .Select(target => target.RecipientKey)
            .ToArray();

        Assert.Equal(new[] { "approver-1", "owner-1" }, highSeverityRecipients);
        Assert.Equal(new[] { "owner-1" }, normalSeverityRecipients);
    }

    [Fact]
    public void NotificationPayload_ContainsOnlyApprovedFields()
    {
        var payload = new CarNotificationPayload(
            car.Number,
            car.Title,
            car.Severity,
            car.Status,
            car.DueDate,
            "CAR closed",
            "http://localhost/cars/example");

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(payload));
        var propertyNames = document.RootElement.EnumerateObject()
            .Select(property => property.Name)
            .Order()
            .ToArray();

        Assert.Equal(
            new[] { "DueDate", "Link", "Number", "Severity", "Status", "Title", "WhatChanged" }.Order(),
            propertyNames);
        Assert.DoesNotContain("Must not enter notification payload", document.RootElement.GetRawText());
    }
}
