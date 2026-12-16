using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Car.Domain.Entities;
using Car.Domain.Notifications;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Car.Web.Notifications;

public sealed class ReminderProcessor(
    CarDbContext dbContext,
    NotificationRules notificationRules,
    TimeProvider timeProvider,
    IConfiguration configuration)
{
    private static readonly JsonSerializerOptions PayloadJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task EnqueueForDateAsync(DateOnly today, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var dueSoonDate = today.AddDays(3);
        var dueSoonCars = await dbContext.CorrectiveActions.AsNoTracking()
            .Where(car => car.DueDate == dueSoonDate
                && car.Status != CarStatus.Closed
                && car.Status != CarStatus.Cancelled)
            .ToListAsync(cancellationToken);
        var overdueCars = await dbContext.CorrectiveActions.AsNoTracking()
            .Where(car => car.DueDate < today
                && car.Status != CarStatus.Closed
                && car.Status != CarStatus.Cancelled)
            .OrderBy(car => car.DueDate)
            .ThenBy(car => car.Number)
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var rows = new List<NotificationOutbox>();
        foreach (var car in dueSoonCars)
        {
            rows.AddRange(CreateEmailRows(
                car,
                notificationRules.ForDueSoon(car, dueSoonDate),
                now));
        }

        foreach (var car in overdueCars)
        {
            rows.AddRange(CreateEmailRows(
                car,
                notificationRules.ForOverdue(car, today),
                now));
        }

        if (overdueCars.Count > 0)
        {
            var target = notificationRules.ForOverdueDigest(today);
            var payloads = overdueCars
                .Select(car => CreatePayload(car, "CAR overdue"))
                .ToArray();
            rows.Add(new NotificationOutbox
            {
                CarId = overdueCars[0].Id,
                EventType = target.EventType,
                Channel = target.Channel,
                Recipient = target.RecipientKey,
                PayloadJson = JsonSerializer.Serialize(payloads, PayloadJsonOptions),
                CreatedAt = now,
                NextAttemptAt = now,
                DedupKey = target.DedupKey
            });
        }

        if (rows.Count > 0)
        {
            var existingKeys = await FindExistingDedupKeysAsync(
                rows.Select(row => row.DedupKey),
                cancellationToken);
            dbContext.NotificationOutbox.AddRange(
                rows.Where(row => !existingKeys.Contains(row.DedupKey)));
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private List<NotificationOutbox> CreateEmailRows(
        CorrectiveAction car,
        IReadOnlyList<NotificationTarget> targets,
        DateTimeOffset now) =>
        targets.Select(target => new NotificationOutbox
        {
            CarId = car.Id,
            EventType = target.EventType,
            Channel = target.Channel,
            Recipient = target.RecipientKey,
            PayloadJson = JsonSerializer.Serialize(
                CreatePayload(car, target.WhatChanged),
                PayloadJsonOptions),
            CreatedAt = now,
            NextAttemptAt = now,
            DedupKey = target.DedupKey
        }).ToList();

    private async Task<HashSet<string>> FindExistingDedupKeysAsync(
        IEnumerable<string> dedupKeys,
        CancellationToken cancellationToken)
    {
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var chunk in dedupKeys.Distinct(StringComparer.Ordinal).Chunk(500))
        {
            var matches = await dbContext.NotificationOutbox.AsNoTracking()
                .Where(row => chunk.Contains(row.DedupKey))
                .Select(row => row.DedupKey)
                .ToListAsync(cancellationToken);
            existing.UnionWith(matches);
        }

        return existing;
    }

    private CarNotificationPayload CreatePayload(CorrectiveAction car, string whatChanged)
    {
        var baseUrl = (configuration["Car:BaseUrl"] ?? "http://localhost:5146").TrimEnd('/');
        return new CarNotificationPayload(
            car.Number,
            car.Title,
            car.Severity,
            car.Status,
            car.DueDate,
            whatChanged,
            $"{baseUrl}/cars/{car.Id:D}");
    }
}
