using Car.Domain.Entities;

namespace Car.Domain.Workflow;

public enum CarRole
{
    Initiator,
    Owner,
    Approver
}

public sealed record CarActor(string UserId, IReadOnlySet<CarRole> Roles);

public sealed record CarWorkflowContext(CarActor Actor, IReadOnlySet<string> ApproverUserIds);

public sealed record WorkflowDecision(
    bool IsAllowed,
    CarStatus? TargetStatus = null,
    string? ErrorCode = null,
    string? Field = null,
    string? ErrorMessage = null)
{
    public static WorkflowDecision Allow(CarStatus targetStatus) =>
        new(true, targetStatus);

    public static WorkflowDecision Deny(string errorCode, string message, string? field = null) =>
        new(false, ErrorCode: errorCode, Field: field, ErrorMessage: message);
}

public sealed class CarWorkflow(TimeProvider timeProvider)
{
    public WorkflowDecision Evaluate(
        CorrectiveAction car,
        CarStatus targetStatus,
        CarWorkflowContext context,
        string? comment = null)
    {
        if (!IsTransitionAllowed(car.Status, targetStatus))
        {
            return WorkflowDecision.Deny(
                "invalid_transition",
                $"Transition from {car.Status} to {targetStatus} is not allowed.");
        }

        if (!IsAuthorized(car, targetStatus, context.Actor))
        {
            return WorkflowDecision.Deny("forbidden", "The user is not authorized to perform this transition.");
        }

        if (targetStatus == CarStatus.Open)
        {
            var requiredFieldResult = ValidateOpenRequirements(car, context.ApproverUserIds);
            if (requiredFieldResult is not null)
            {
                return requiredFieldResult;
            }

            var today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
            if (car.DueDate < today)
            {
                return WorkflowDecision.Deny(
                    "past_due_date",
                    "Due date must be today or later.",
                    nameof(car.DueDate));
            }
        }

        var transitionRequirements = targetStatus switch
        {
            CarStatus.RootCauseAnalysis => Required(car.ContainmentAction, nameof(car.ContainmentAction)),
            CarStatus.CorrectiveAction when car.Status == CarStatus.RootCauseAnalysis =>
                Required(car.RootCause, nameof(car.RootCause)),
            CarStatus.Verification => Required(car.CorrectiveActionPlan, nameof(car.CorrectiveActionPlan)),
            CarStatus.Closed => Required(car.VerificationNotes, nameof(car.VerificationNotes)),
            CarStatus.CorrectiveAction when car.Status == CarStatus.Verification =>
                Required(comment, "Comment"),
            CarStatus.Cancelled => Required(comment, "Comment"),
            _ => null
        };

        return transitionRequirements ?? WorkflowDecision.Allow(targetStatus);
    }

    private static bool IsTransitionAllowed(CarStatus from, CarStatus to) =>
        (from, to) switch
        {
            (CarStatus.Draft, CarStatus.Open) => true,
            (CarStatus.Open, CarStatus.Containment) => true,
            (CarStatus.Containment, CarStatus.RootCauseAnalysis) => true,
            (CarStatus.RootCauseAnalysis, CarStatus.CorrectiveAction) => true,
            (CarStatus.CorrectiveAction, CarStatus.Verification) => true,
            (CarStatus.Verification, CarStatus.Closed) => true,
            (CarStatus.Verification, CarStatus.CorrectiveAction) => true,
            (_, CarStatus.Cancelled) when from is not CarStatus.Closed and not CarStatus.Cancelled => true,
            _ => false
        };

    private static bool IsAuthorized(CorrectiveAction car, CarStatus targetStatus, CarActor actor)
    {
        if (targetStatus == CarStatus.Open)
        {
            return actor.Roles.Contains(CarRole.Initiator)
                && string.Equals(actor.UserId, car.InitiatorId, StringComparison.Ordinal);
        }

        if (targetStatus == CarStatus.Closed
            || (targetStatus == CarStatus.CorrectiveAction && car.Status == CarStatus.Verification)
            || targetStatus == CarStatus.Cancelled)
        {
            return actor.Roles.Contains(CarRole.Approver);
        }

        return actor.Roles.Contains(CarRole.Approver)
            || (actor.Roles.Contains(CarRole.Owner)
                && string.Equals(actor.UserId, car.OwnerId, StringComparison.Ordinal));
    }

    private static WorkflowDecision? ValidateOpenRequirements(
        CorrectiveAction car,
        IReadOnlySet<string> approverUserIds)
    {
        var requiredFields = new (string? Value, string Name)[]
        {
            (car.Title, nameof(car.Title)),
            (car.Description, nameof(car.Description)),
            (car.Plant, nameof(car.Plant)),
            (car.OwnerId, nameof(car.OwnerId)),
            (car.ApproverId, nameof(car.ApproverId))
        };

        foreach (var (value, name) in requiredFields)
        {
            var result = Required(value, name);
            if (result is not null)
            {
                return result;
            }
        }

        if (car.Title!.Length > 200)
        {
            return WorkflowDecision.Deny("invalid_field", "Title must be 200 characters or fewer.", nameof(car.Title));
        }

        if (car.Description!.Length > 4_000)
        {
            return WorkflowDecision.Deny(
                "invalid_field",
                "Description must be 4,000 characters or fewer.",
                nameof(car.Description));
        }

        if (car.Source == CarSource.Unspecified)
        {
            return WorkflowDecision.Deny("required_field", "Source is required.", nameof(car.Source));
        }

        if (!Enum.IsDefined(car.Source))
        {
            return WorkflowDecision.Deny("invalid_field", "Source is not a supported choice.", nameof(car.Source));
        }

        if (car.Severity == CarSeverity.Unspecified)
        {
            return WorkflowDecision.Deny("required_field", "Severity is required.", nameof(car.Severity));
        }

        if (!Enum.IsDefined(car.Severity))
        {
            return WorkflowDecision.Deny(
                "invalid_field",
                "Severity is not a supported choice.",
                nameof(car.Severity));
        }

        if (!approverUserIds.Contains(car.ApproverId!))
        {
            return WorkflowDecision.Deny(
                "invalid_field",
                "The assigned approver must hold the Car.Approver role.",
                nameof(car.ApproverId));
        }

        if (car.DueDate is null)
        {
            return WorkflowDecision.Deny("required_field", "Due date is required.", nameof(car.DueDate));
        }

        return null;
    }

    private static WorkflowDecision? Required(string? value, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? WorkflowDecision.Deny("required_field", $"{field} is required.", field)
            : null;
}
