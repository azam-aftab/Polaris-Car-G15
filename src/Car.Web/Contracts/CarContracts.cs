using System.ComponentModel.DataAnnotations;
using Car.Domain.Entities;

namespace Car.Web.Contracts;

/// <summary>Fields used to create a CAR in Draft status.</summary>
public sealed record CreateCarRequest
{
    /// <summary>The CAR title.</summary>
    [Required, StringLength(200, MinimumLength = 1)]
    public required string Title { get; init; }

    /// <summary>A description of the nonconformance.</summary>
    [Required, StringLength(4_000, MinimumLength = 1)]
    public required string Description { get; init; }

    /// <summary>The source category.</summary>
    [Required]
    public required CarSource Source { get; init; }

    /// <summary>The CAR severity.</summary>
    [Required]
    public required CarSeverity Severity { get; init; }

    /// <summary>The plant where the issue occurred.</summary>
    [Required, StringLength(200, MinimumLength = 1)]
    public required string Plant { get; init; }

    /// <summary>The production line, when applicable.</summary>
    [StringLength(200)]
    public string? Line { get; init; }

    /// <summary>The affected part number, when applicable.</summary>
    [StringLength(100)]
    public string? PartNumber { get; init; }
}

/// <summary>Replacement values for editable CAR fields, including the expected row version.</summary>
public sealed record UpdateCarRequest
{
    /// <summary>The latest RowVersion returned by the CAR detail endpoint, encoded as Base64.</summary>
    [Required]
    public required string RowVersion { get; init; }

    /// <summary>The CAR title.</summary>
    [Required, StringLength(200, MinimumLength = 1)]
    public required string Title { get; init; }

    /// <summary>A description of the nonconformance.</summary>
    [Required, StringLength(4_000, MinimumLength = 1)]
    public required string Description { get; init; }

    /// <summary>The source category.</summary>
    [Required]
    public required CarSource Source { get; init; }

    /// <summary>The CAR severity.</summary>
    [Required]
    public required CarSeverity Severity { get; init; }

    /// <summary>The plant where the issue occurred.</summary>
    [Required, StringLength(200, MinimumLength = 1)]
    public required string Plant { get; init; }

    /// <summary>The production line, when applicable.</summary>
    [StringLength(200)]
    public string? Line { get; init; }

    /// <summary>The affected part number, when applicable.</summary>
    [StringLength(100)]
    public string? PartNumber { get; init; }

    /// <summary>The assigned owner user ID.</summary>
    [StringLength(320)]
    public string? OwnerId { get; init; }

    /// <summary>The assigned approver user ID.</summary>
    [StringLength(320)]
    public string? ApproverId { get; init; }

    /// <summary>The due date.</summary>
    public DateOnly? DueDate { get; init; }

    /// <summary>The containment action, editable during Containment.</summary>
    [StringLength(4_000)]
    public string? ContainmentAction { get; init; }

    /// <summary>The root cause, editable during Root Cause Analysis.</summary>
    [StringLength(4_000)]
    public string? RootCause { get; init; }

    /// <summary>The corrective action plan, editable during Corrective Action.</summary>
    [StringLength(4_000)]
    public string? CorrectiveActionPlan { get; init; }

    /// <summary>The verification notes, editable by an approver during Verification.</summary>
    [StringLength(4_000)]
    public string? VerificationNotes { get; init; }
}

/// <summary>A workflow transition command.</summary>
public sealed record TransitionCarRequest
{
    /// <summary>The requested target status.</summary>
    [Required]
    public required CarStatus ToStatus { get; init; }

    /// <summary>The required rejection or cancellation comment.</summary>
    [StringLength(4_000)]
    public string? Comment { get; init; }
}

/// <summary>A CAR summary returned in list results.</summary>
public sealed record CarListItemResponse(
    Guid Id,
    string Number,
    string? Title,
    CarSeverity Severity,
    CarStatus Status,
    string? Plant,
    string? OwnerId,
    DateOnly? DueDate,
    DateTimeOffset CreatedAt);

/// <summary>A page of CARs and its paging metadata.</summary>
public sealed record PagedCarsResponse(
    IReadOnlyList<CarListItemResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>An immutable CAR history event.</summary>
public sealed record CarHistoryResponse(
    DateTimeOffset Timestamp,
    string UserId,
    string Action,
    CarStatus? FromStatus,
    CarStatus? ToStatus,
    string? Field,
    string? OldValue,
    string? NewValue,
    string? Comment);

/// <summary>A CAR and its append-only history.</summary>
public sealed record CarDetailsResponse(
    Guid Id,
    string Number,
    string? Title,
    string? Description,
    CarSource Source,
    CarSeverity Severity,
    string? Plant,
    string? Line,
    string? PartNumber,
    string? InitiatorId,
    string? OwnerId,
    string? ApproverId,
    DateOnly? DueDate,
    string? ContainmentAction,
    string? RootCause,
    string? CorrectiveActionPlan,
    string? VerificationNotes,
    CarStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    string? CancellationComment,
    string RowVersion,
    IReadOnlyList<CarHistoryResponse> History);

/// <summary>Dashboard counts by CAR status and severity, plus the overdue count.</summary>
public sealed record CarSummaryResponse(
    IReadOnlyDictionary<CarStatus, int> ByStatus,
    IReadOnlyDictionary<CarSeverity, int> BySeverity,
    int OverdueCount);

/// <summary>A workflow transition currently permitted for the signed-in user and CAR.</summary>
public sealed record AvailableTransitionResponse(CarStatus ToStatus, bool RequiresComment);

/// <summary>A user that can be assigned a requested CAR role.</summary>
public sealed record CarAssigneeResponse(string Id, string UserName, string DisplayName);

/// <summary>Filter, sort, and paging options for the CAR list.</summary>
public sealed record CarListQueryParameters
{
    /// <summary>Filter by workflow status.</summary>
    public CarStatus? Status { get; init; }

    /// <summary>Filter by severity.</summary>
    public CarSeverity? Severity { get; init; }

    /// <summary>Filter by exact plant name.</summary>
    public string? Plant { get; init; }

    /// <summary>Filter by assigned owner ID.</summary>
    public string? OwnerId { get; init; }

    /// <summary>When true, return overdue CARs; when false, exclude them.</summary>
    public bool? Overdue { get; init; }

    /// <summary>Search CAR number, title, or part number.</summary>
    public string? Search { get; init; }

    /// <summary>Sort column: dueDate or createdAt.</summary>
    public string? SortBy { get; init; }

    /// <summary>Sort direction: asc or desc.</summary>
    public string? SortDirection { get; init; }

    /// <summary>One-based page number.</summary>
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    /// <summary>Page size from 1 to 100.</summary>
    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
