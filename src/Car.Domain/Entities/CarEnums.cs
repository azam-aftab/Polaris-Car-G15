namespace Car.Domain.Entities;

public enum CarSource
{
    Unspecified,
    InternalAudit,
    CustomerComplaint,
    ProductionNonconformance,
    Supplier
}

public enum CarSeverity
{
    Unspecified,
    Low,
    Medium,
    High,
    Critical
}

public enum CarStatus
{
    Draft,
    Open,
    Containment,
    RootCauseAnalysis,
    CorrectiveAction,
    Verification,
    Closed,
    Cancelled
}

public enum NotificationChannel
{
    Email,
    Teams
}
