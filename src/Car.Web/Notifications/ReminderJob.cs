using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Car.Web.Notifications;

public sealed class ReminderJob(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ReminderJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow();
            var nextRun = NextRunAtSevenLocal(now, timeProvider.LocalTimeZone);
            try
            {
                await Task.Delay(nextRun - now, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            var today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var reminderProcessor = scope.ServiceProvider.GetRequiredService<ReminderProcessor>();
                    await reminderProcessor.EnqueueForDateAsync(today, stoppingToken);
                    break;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Daily CAR reminder enqueue failed for {Date}.", today);
                    try
                    {
                        await Task.Delay(TimeSpan.FromMinutes(1), timeProvider, stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        return;
                    }
                }
            }
        }
    }

    public static DateTimeOffset NextRunAtSevenLocal(DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var localNow = TimeZoneInfo.ConvertTime(now, timeZone);
        var localRunTime = DateTime.SpecifyKind(localNow.Date.AddHours(7), DateTimeKind.Unspecified);
        if (localNow.TimeOfDay > TimeSpan.FromHours(7))
        {
            localRunTime = localRunTime.AddDays(1);
        }

        while (timeZone.IsInvalidTime(localRunTime))
        {
            localRunTime = localRunTime.AddMinutes(1);
        }

        var utcRunTime = TimeZoneInfo.ConvertTimeToUtc(localRunTime, timeZone);
        return new DateTimeOffset(utcRunTime, TimeSpan.Zero);
    }
}
