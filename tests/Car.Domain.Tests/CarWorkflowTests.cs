using Car.Domain.Entities;
using Car.Domain.Workflow;

namespace Car.Domain.Tests;

public sealed class CarWorkflowTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);
    private readonly CarWorkflow _workflow = new(new FixedTimeProvider(
        new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero)));

    [Theory]
    [InlineData(CarStatus.Draft, CarStatus.Open)]
    [InlineData(CarStatus.Open, CarStatus.Containment)]
    [InlineData(CarStatus.Containment, CarStatus.RootCauseAnalysis)]
    [InlineData(CarStatus.RootCauseAnalysis, CarStatus.CorrectiveAction)]
    [InlineData(CarStatus.CorrectiveAction, CarStatus.Verification)]
    [InlineData(CarStatus.Verification, CarStatus.Closed)]
    [InlineData(CarStatus.Verification, CarStatus.CorrectiveAction)]
    [InlineData(CarStatus.Draft, CarStatus.Cancelled)]
    [InlineData(CarStatus.Open, CarStatus.Cancelled)]
    [InlineData(CarStatus.Containment, CarStatus.Cancelled)]
    [InlineData(CarStatus.RootCauseAnalysis, CarStatus.Cancelled)]
    [InlineData(CarStatus.CorrectiveAction, CarStatus.Cancelled)]
    [InlineData(CarStatus.Verification, CarStatus.Cancelled)]
    public void Evaluate_AllowsEachDefinedTransition(CarStatus from, CarStatus to)
    {
        var car = CompleteCar(from);
        var actor = ActorFor(from, to);
        var comment = to is CarStatus.CorrectiveAction or CarStatus.Cancelled ? "Reviewed" : null;

        var result = _workflow.Evaluate(car, to, ContextFor(actor), comment);

        Assert.True(result.IsAllowed, result.ErrorMessage);
        Assert.Equal(to, result.TargetStatus);
    }

    [Fact]
    public void Evaluate_RejectsEveryTransitionOutsideTheDefinedTable()
    {
        var allowed = new HashSet<(CarStatus From, CarStatus To)>
        {
            (CarStatus.Draft, CarStatus.Open),
            (CarStatus.Open, CarStatus.Containment),
            (CarStatus.Containment, CarStatus.RootCauseAnalysis),
            (CarStatus.RootCauseAnalysis, CarStatus.CorrectiveAction),
            (CarStatus.CorrectiveAction, CarStatus.Verification),
            (CarStatus.Verification, CarStatus.Closed),
            (CarStatus.Verification, CarStatus.CorrectiveAction)
        };

        foreach (var from in Enum.GetValues<CarStatus>())
        {
            if (from is not CarStatus.Closed and not CarStatus.Cancelled)
            {
                allowed.Add((from, CarStatus.Cancelled));
            }

            foreach (var to in Enum.GetValues<CarStatus>())
            {
                if (allowed.Contains((from, to)))
                {
                    continue;
                }

                var result = _workflow.Evaluate(
                    CompleteCar(from),
                    to,
                    ContextFor(AllRolesActor()),
                    "Required comment");

                Assert.False(result.IsAllowed, $"{from} -> {to} should be rejected.");
                Assert.Equal("invalid_transition", result.ErrorCode);
            }
        }
    }

    [Fact]
    public void Evaluate_RequiresInitiatorRoleAndCreatorOwnershipToOpen()
    {
        var car = CompleteCar(CarStatus.Draft);

        var wrongRole = _workflow.Evaluate(car, CarStatus.Open, ContextFor(OwnerActor()));
        var wrongCreator = _workflow.Evaluate(car, CarStatus.Open, ContextFor(InitiatorActor("someone-else")));

        Assert.Equal("forbidden", wrongRole.ErrorCode);
        Assert.Equal("forbidden", wrongCreator.ErrorCode);
    }

    [Fact]
    public void Evaluate_RequiresAssignedOwnerOrApproverForOwnerTransitions()
    {
        var car = CompleteCar(CarStatus.Open);

        var wrongOwner = _workflow.Evaluate(car, CarStatus.Containment, ContextFor(OwnerActor("another-owner")));
        var approverOverride = _workflow.Evaluate(car, CarStatus.Containment, ContextFor(ApproverActor()));

        Assert.Equal("forbidden", wrongOwner.ErrorCode);
        Assert.True(approverOverride.IsAllowed, approverOverride.ErrorMessage);
    }

    [Fact]
    public void Evaluate_RequiresApproverForCloseRejectAndCancel()
    {
        var close = _workflow.Evaluate(
            CompleteCar(CarStatus.Verification),
            CarStatus.Closed,
            ContextFor(OwnerActor()));
        var reject = _workflow.Evaluate(
            CompleteCar(CarStatus.Verification),
            CarStatus.CorrectiveAction,
            ContextFor(OwnerActor()),
            "Needs more evidence");
        var cancel = _workflow.Evaluate(
            CompleteCar(CarStatus.Open),
            CarStatus.Cancelled,
            ContextFor(OwnerActor()),
            "No longer needed");

        Assert.Equal("forbidden", close.ErrorCode);
        Assert.Equal("forbidden", reject.ErrorCode);
        Assert.Equal("forbidden", cancel.ErrorCode);
    }

    [Theory]
    [InlineData(nameof(CorrectiveAction.Title))]
    [InlineData(nameof(CorrectiveAction.Description))]
    [InlineData(nameof(CorrectiveAction.Plant))]
    [InlineData(nameof(CorrectiveAction.OwnerId))]
    [InlineData(nameof(CorrectiveAction.ApproverId))]
    [InlineData(nameof(CorrectiveAction.Source))]
    [InlineData(nameof(CorrectiveAction.Severity))]
    [InlineData(nameof(CorrectiveAction.DueDate))]
    public void Evaluate_RequiresEveryOpenField(string missingField)
    {
        var car = CompleteCar(CarStatus.Draft);
        switch (missingField)
        {
            case nameof(CorrectiveAction.Title):
                car.Title = " ";
                break;
            case nameof(CorrectiveAction.Description):
                car.Description = null;
                break;
            case nameof(CorrectiveAction.Plant):
                car.Plant = null;
                break;
            case nameof(CorrectiveAction.OwnerId):
                car.OwnerId = null;
                break;
            case nameof(CorrectiveAction.ApproverId):
                car.ApproverId = null;
                break;
            case nameof(CorrectiveAction.Source):
                car.Source = CarSource.Unspecified;
                break;
            case nameof(CorrectiveAction.Severity):
                car.Severity = CarSeverity.Unspecified;
                break;
            case nameof(CorrectiveAction.DueDate):
                car.DueDate = null;
                break;
        }

        var result = _workflow.Evaluate(car, CarStatus.Open, ContextFor(InitiatorActor()));

        Assert.Equal("required_field", result.ErrorCode);
        Assert.Equal(missingField, result.Field);
    }

    [Theory]
    [InlineData(CarStatus.Containment, CarStatus.RootCauseAnalysis, nameof(CorrectiveAction.ContainmentAction))]
    [InlineData(CarStatus.RootCauseAnalysis, CarStatus.CorrectiveAction, nameof(CorrectiveAction.RootCause))]
    [InlineData(CarStatus.CorrectiveAction, CarStatus.Verification, nameof(CorrectiveAction.CorrectiveActionPlan))]
    [InlineData(CarStatus.Verification, CarStatus.Closed, nameof(CorrectiveAction.VerificationNotes))]
    public void Evaluate_RequiresTheFieldForEachWorkflowStep(
        CarStatus from,
        CarStatus to,
        string missingField)
    {
        var car = CompleteCar(from);
        switch (missingField)
        {
            case nameof(CorrectiveAction.ContainmentAction):
                car.ContainmentAction = null;
                break;
            case nameof(CorrectiveAction.RootCause):
                car.RootCause = null;
                break;
            case nameof(CorrectiveAction.CorrectiveActionPlan):
                car.CorrectiveActionPlan = null;
                break;
            case nameof(CorrectiveAction.VerificationNotes):
                car.VerificationNotes = null;
                break;
        }

        var result = _workflow.Evaluate(car, to, ContextFor(ActorFor(from, to)));

        Assert.Equal("required_field", result.ErrorCode);
        Assert.Equal(missingField, result.Field);
    }

    [Theory]
    [InlineData(CarStatus.Verification, CarStatus.CorrectiveAction)]
    [InlineData(CarStatus.Open, CarStatus.Cancelled)]
    public void Evaluate_RequiresCommentForRejectAndCancel(CarStatus from, CarStatus to)
    {
        var result = _workflow.Evaluate(CompleteCar(from), to, ContextFor(ApproverActor()));

        Assert.Equal("required_field", result.ErrorCode);
        Assert.Equal("Comment", result.Field);
    }

    [Fact]
    public void Evaluate_RejectsPastDueDate()
    {
        var car = CompleteCar(CarStatus.Draft);
        car.DueDate = Today.AddDays(-1);

        var result = _workflow.Evaluate(car, CarStatus.Open, ContextFor(InitiatorActor()));

        Assert.Equal("past_due_date", result.ErrorCode);
        Assert.Equal(nameof(CorrectiveAction.DueDate), result.Field);
    }

    [Fact]
    public void Evaluate_AcceptsDueDateEqualToToday()
    {
        var car = CompleteCar(CarStatus.Draft);
        car.DueDate = Today;

        var result = _workflow.Evaluate(car, CarStatus.Open, ContextFor(InitiatorActor()));

        Assert.True(result.IsAllowed, result.ErrorMessage);
    }

    [Fact]
    public void Evaluate_RejectsAnAssignedApproverWithoutTheApproverRole()
    {
        var context = new CarWorkflowContext(
            InitiatorActor(),
            new HashSet<string>(StringComparer.Ordinal));

        var result = _workflow.Evaluate(CompleteCar(CarStatus.Draft), CarStatus.Open, context);

        Assert.Equal("invalid_field", result.ErrorCode);
        Assert.Equal(nameof(CorrectiveAction.ApproverId), result.Field);
    }

    [Fact]
    public void Evaluate_DoesNotMutateTheCar()
    {
        var car = CompleteCar(CarStatus.Draft);

        _workflow.Evaluate(car, CarStatus.Open, ContextFor(InitiatorActor()));

        Assert.Equal(CarStatus.Draft, car.Status);
    }

    private static CorrectiveAction CompleteCar(CarStatus status) => new()
    {
        Number = "CAR-2026-0001",
        Title = "Sample CAR",
        Description = "Synthetic description",
        Source = CarSource.InternalAudit,
        Severity = CarSeverity.Medium,
        Plant = "Plant 1",
        InitiatorId = "initiator-1",
        OwnerId = "owner-1",
        ApproverId = "approver-1",
        DueDate = Today,
        ContainmentAction = "Containment recorded",
        RootCause = "Root cause recorded",
        CorrectiveActionPlan = "Corrective action recorded",
        VerificationNotes = "Verification recorded",
        Status = status
    };

    private static CarActor ActorFor(CarStatus from, CarStatus to) =>
        to == CarStatus.Open
            ? InitiatorActor()
            : to is CarStatus.Closed
                || (to == CarStatus.CorrectiveAction && from == CarStatus.Verification)
                || to == CarStatus.Cancelled
                ? ApproverActor()
                : OwnerActor();

    private static CarActor InitiatorActor(string userId = "initiator-1") =>
        new(userId, new HashSet<CarRole> { CarRole.Initiator });

    private static CarActor OwnerActor(string userId = "owner-1") =>
        new(userId, new HashSet<CarRole> { CarRole.Owner });

    private static CarActor ApproverActor() =>
        new("approver-1", new HashSet<CarRole> { CarRole.Approver });

    private static CarActor AllRolesActor() =>
        new("initiator-1", new HashSet<CarRole>
        {
            CarRole.Initiator,
            CarRole.Owner,
            CarRole.Approver
        });

    private static CarWorkflowContext ContextFor(CarActor actor) =>
        new(actor, new HashSet<string>(StringComparer.Ordinal) { "approver-1" });

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
