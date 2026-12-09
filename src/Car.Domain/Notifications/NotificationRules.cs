using Car.Domain.Entities;

namespace Car.Domain.Notifications;

public static class NotificationEventTypes
{
    public const string CarOpened = "CarOpened";
    public const string OwnerReassigned = "OwnerReassigned";
    public const string SentToVerification = "SentToVerification";
    public const string CarRejected = "CarRejected";
    public const string CarClosed = "CarClosed";
    public const string CarCancelled = "CarCancelled";
    public const string DueSoonReminder = "DueSoonReminder";
    public const string OverdueReminder = "OverdueReminder";
    public const string OverdueDigest = "OverdueDigest";
}

public sealed record NotificationTarget(
    string EventType,
    NotificationChannel Channel,
    string RecipientKey,
    string WhatChanged,
    string DedupKey);

public sealed class NotificationRules
{
    public const string TeamsChannelRecipientKey = "CAR_TEAMS_CHANNEL";

    public IReadOnlyList<NotificationTarget> ForTransition(
        CorrectiveAction car,
        CarStatus fromStatus,
        CarStatus toStatus,
        Guid eventId)
    {
        var transition = (fromStatus, toStatus);
        var (eventType, whatChanged, userIds, includeTeams) = transition switch
        {
            (CarStatus.Draft, CarStatus.Open) =>
                (NotificationEventTypes.CarOpened, "CAR opened",
                    DistinctRecipients(car.OwnerId, car.ApproverId), true),
            (CarStatus.CorrectiveAction, CarStatus.Verification) =>
                (NotificationEventTypes.SentToVerification, "Sent to verification",
                    DistinctRecipients(car.ApproverId), false),
            (CarStatus.Verification, CarStatus.Closed) =>
                (NotificationEventTypes.CarClosed, "CAR closed",
                    DistinctRecipients(car.InitiatorId, car.OwnerId), true),
            (CarStatus.Verification, CarStatus.CorrectiveAction) =>
                (NotificationEventTypes.CarRejected, "CAR rejected",
                    DistinctRecipients(car.OwnerId), false),
            (_, CarStatus.Cancelled) when fromStatus is not CarStatus.Closed and not CarStatus.Cancelled =>
                (NotificationEventTypes.CarCancelled, "CAR cancelled",
                    DistinctRecipients(car.InitiatorId, car.OwnerId), true),
            _ => (null, null, Array.Empty<string>(), false)
        };

        if (eventType is null)
        {
            return [];
        }

        var targets = userIds
            .Select(userId => CreateTarget(
                car.Id,
                eventId,
                eventType,
                NotificationChannel.Email,
                userId,
                whatChanged!))
            .ToList();
        if (includeTeams)
        {
            targets.Add(CreateTarget(
                car.Id,
                eventId,
                eventType,
                NotificationChannel.Teams,
                TeamsChannelRecipientKey,
                whatChanged!));
        }

        return targets;
    }

    public IReadOnlyList<NotificationTarget> ForOwnerReassignment(
        Guid carId,
        string? previousOwnerId,
        string? newOwnerId,
        Guid eventId)
    {
        if (string.IsNullOrWhiteSpace(previousOwnerId)
            || string.IsNullOrWhiteSpace(newOwnerId)
            || string.Equals(previousOwnerId, newOwnerId, StringComparison.Ordinal))
        {
            return [];
        }

        return
        [
            CreateTarget(
                carId,
                eventId,
                NotificationEventTypes.OwnerReassigned,
                NotificationChannel.Email,
                newOwnerId,
                "Owner reassigned")
        ];
    }

    public IReadOnlyList<NotificationTarget> ForDueSoon(CorrectiveAction car, DateOnly dueDate)
    {
        if (string.IsNullOrWhiteSpace(car.OwnerId))
        {
            return [];
        }

        return
        [
            CreateReminderTarget(
                car.Id,
                NotificationEventTypes.DueSoonReminder,
                car.OwnerId,
                dueDate,
                "Due in 3 days")
        ];
    }

    public IReadOnlyList<NotificationTarget> ForOverdue(CorrectiveAction car, DateOnly today)
    {
        var recipients = DistinctRecipients(
            car.OwnerId,
            car.Severity is CarSeverity.High or CarSeverity.Critical ? car.ApproverId : null);
        return recipients
            .Select(userId => CreateReminderTarget(
                car.Id,
                NotificationEventTypes.OverdueReminder,
                userId,
                today,
                "CAR overdue"))
            .ToArray();
    }

    public NotificationTarget ForOverdueDigest(DateOnly today) =>
        new(
            NotificationEventTypes.OverdueDigest,
            NotificationChannel.Teams,
            TeamsChannelRecipientKey,
            "Daily overdue digest",
            $"{NotificationEventTypes.OverdueDigest}:{today:yyyyMMdd}:{TeamsChannelRecipientKey}");

    private static NotificationTarget CreateTarget(
        Guid carId,
        Guid eventId,
        string eventType,
        NotificationChannel channel,
        string recipientKey,
        string whatChanged) =>
        new(
            eventType,
            channel,
            recipientKey,
            whatChanged,
            $"{eventType}:{carId:N}:{eventId:N}:{channel}:{recipientKey}");

    private static NotificationTarget CreateReminderTarget(
        Guid carId,
        string eventType,
        string recipientId,
        DateOnly date,
        string whatChanged) =>
        new(
            eventType,
            NotificationChannel.Email,
            recipientId,
            whatChanged,
            $"{eventType}:{carId:N}:{date:yyyyMMdd}:{recipientId}");

    private static string[] DistinctRecipients(params string?[] userIds) =>
        userIds
            .Where(userId => !string.IsNullOrWhiteSpace(userId))
            .Select(userId => userId!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
}
