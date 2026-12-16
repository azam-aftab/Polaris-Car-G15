using Car.Domain.Entities;

namespace Car.Domain.Notifications;

public sealed record CarNotificationPayload(
    string Number,
    string? Title,
    CarSeverity Severity,
    CarStatus Status,
    DateOnly? DueDate,
    string WhatChanged,
    string Link);
