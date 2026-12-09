using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Car.Domain.Entities;
using Car.Domain.Notifications;
using Car.Domain.Workflow;
using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Car.Web.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Car.Web.Services;

public sealed class CarService(
    CarDbContext dbContext,
    CarWorkflow workflow,
    TimeProvider timeProvider,
    NotificationRules notificationRules,
    IConfiguration configuration) : ICarService
{
    private static readonly CarStatus[] Statuses = Enum.GetValues<CarStatus>();
    private static readonly JsonSerializerOptions NotificationSerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private static readonly CarSeverity[] Severities = Enum.GetValues<CarSeverity>()
        .Where(value => value != CarSeverity.Unspecified)
        .ToArray();

    public async Task<MeResponse> GetMeAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
        if (user is null)
        {
            throw CarApiException.Forbidden();
        }

        var roles = await dbContext.UserRoles.AsNoTracking()
            .Where(role => role.UserId == userId)
            .OrderBy(role => role.Role)
            .Select(role => role.Role)
            .ToListAsync(cancellationToken);

        if (roles.Count == 0)
        {
            throw CarApiException.Forbidden();
        }

        return new MeResponse(user.Id, user.UserName, user.DisplayName, roles);
    }

    public async Task<CarSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var byStatusRows = await dbContext.CorrectiveActions.AsNoTracking()
            .GroupBy(car => car.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var bySeverityRows = await dbContext.CorrectiveActions.AsNoTracking()
            .GroupBy(car => car.Severity)
            .Select(group => new { Severity = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var today = Today();
        var overdueCount = await OverdueCars(dbContext.CorrectiveActions.AsNoTracking(), today)
            .CountAsync(cancellationToken);

        return new CarSummaryResponse(
            Statuses.ToDictionary(status => status, status =>
                byStatusRows.FirstOrDefault(row => row.Status == status)?.Count ?? 0),
            Severities.ToDictionary(severity => severity, severity =>
                bySeverityRows.FirstOrDefault(row => row.Severity == severity)?.Count ?? 0),
            overdueCount);
    }

    public async Task<PagedCarsResponse> GetCarsAsync(
        CarListQuery query,
        CancellationToken cancellationToken)
    {
        if (query.Page < 1 || query.PageSize is < 1 or > 100)
        {
            throw CarApiException.BadRequest("Page must be positive and pageSize must be between 1 and 100.");
        }

        var direction = query.SortDirection?.Trim().ToLowerInvariant() ?? "desc";
        if (direction is not "asc" and not "desc")
        {
            throw CarApiException.BadRequest("sortDirection must be 'asc' or 'desc'.", "sortDirection");
        }

        var sortBy = query.SortBy?.Trim().ToLowerInvariant() ?? "createdat";
        if (sortBy is not "duedate" and not "createdat")
        {
            throw CarApiException.BadRequest("sortBy must be 'dueDate' or 'createdAt'.", "sortBy");
        }

        IQueryable<CorrectiveAction> cars = dbContext.CorrectiveActions.AsNoTracking();
        if (query.Status is not null)
        {
            cars = cars.Where(car => car.Status == query.Status);
        }

        if (query.Severity is not null)
        {
            cars = cars.Where(car => car.Severity == query.Severity);
        }

        if (!string.IsNullOrWhiteSpace(query.Plant))
        {
            cars = cars.Where(car => car.Plant == query.Plant);
        }

        if (!string.IsNullOrWhiteSpace(query.OwnerId))
        {
            cars = cars.Where(car => car.OwnerId == query.OwnerId);
        }

        if (query.Overdue is not null)
        {
            var overdueCars = OverdueCars(cars, Today());
            cars = query.Overdue.Value
                ? overdueCars
                : cars.Where(car => car.DueDate == null
                    || car.DueDate >= Today()
                    || car.Status == CarStatus.Closed
                    || car.Status == CarStatus.Cancelled);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            cars = cars.Where(car =>
                car.Number.Contains(search)
                || (car.Title != null && car.Title.Contains(search))
                || (car.PartNumber != null && car.PartNumber.Contains(search)));
        }

        var totalCount = await cars.CountAsync(cancellationToken);
        cars = (sortBy, direction) switch
        {
            ("duedate", "asc") => cars.OrderBy(car => car.DueDate).ThenBy(car => car.CreatedAt),
            ("duedate", _) => cars.OrderByDescending(car => car.DueDate).ThenByDescending(car => car.CreatedAt),
            ("createdat", "asc") => cars.OrderBy(car => car.CreatedAt),
            _ => cars.OrderByDescending(car => car.CreatedAt)
        };

        var items = await cars
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(car => new CarListItemResponse(
                car.Id,
                car.Number,
                car.Title,
                car.Severity,
                car.Status,
                car.Plant,
                car.OwnerId,
                car.DueDate,
                car.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedCarsResponse(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<CarDetailsResponse> GetCarAsync(Guid id, CancellationToken cancellationToken)
    {
        var car = await dbContext.CorrectiveActions.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (car is null)
        {
            throw CarApiException.NotFound();
        }

        return await ToDetailsResponseAsync(car, cancellationToken);
    }

    public async Task<IReadOnlyList<AvailableTransitionResponse>> GetAvailableTransitionsAsync(
        Guid id,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken)
    {
        var car = await dbContext.CorrectiveActions.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (car is null)
        {
            throw CarApiException.NotFound();
        }

        var approverIds = await dbContext.UserRoles.AsNoTracking()
            .Where(role => role.Role == "Car.Approver")
            .Select(role => role.UserId)
            .ToHashSetAsync(cancellationToken);
        var context = new CarWorkflowContext(new CarActor(userId, roles), approverIds);

        return Enum.GetValues<CarStatus>()
            .Where(targetStatus => targetStatus != car.Status)
            .Select(targetStatus =>
            {
                var requiresComment = targetStatus == CarStatus.Cancelled
                    || (car.Status == CarStatus.Verification
                        && targetStatus == CarStatus.CorrectiveAction);
                var decision = workflow.Evaluate(
                    car,
                    targetStatus,
                    context,
                    requiresComment ? "Transition comment" : null);
                return (targetStatus, requiresComment, decision);
            })
            .Where(candidate => candidate.decision.IsAllowed)
            .Select(candidate => new AvailableTransitionResponse(
                candidate.targetStatus,
                candidate.requiresComment))
            .ToArray();
    }

    public async Task<CarDetailsResponse> CreateCarAsync(
        CreateCarRequest request,
        string initiatorId,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 200)
        {
            throw CarApiException.BadRequest("Idempotency-Key is required and must be 200 characters or fewer.",
                "Idempotency-Key");
        }

        ValidateChoiceValues(request.Source, request.Severity);
        var serializedRequest = JsonSerializer.SerializeToUtf8Bytes(request);
        var requestHash = Convert.ToHexString(SHA256.HashData(serializedRequest));

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var existingRequest = await dbContext.CreateIdempotency.AsNoTracking()
            .SingleOrDefaultAsync(record =>
                record.UserId == initiatorId && record.Key == idempotencyKey,
                cancellationToken);
        if (existingRequest is not null)
        {
            if (!string.Equals(existingRequest.RequestHash, requestHash, StringComparison.Ordinal))
            {
                throw CarApiException.Conflict(
                    "This Idempotency-Key was already used with a different request.");
            }

            var existingCar = await dbContext.CorrectiveActions.AsNoTracking()
                .SingleOrDefaultAsync(car => car.Id == existingRequest.CarId, cancellationToken);
            if (existingCar is null)
            {
                throw new InvalidOperationException("The idempotency record references a missing CAR.");
            }

            await transaction.CommitAsync(cancellationToken);
            return await ToDetailsResponseAsync(existingCar, cancellationToken);
        }

        var now = timeProvider.GetUtcNow();
        var car = new CorrectiveAction
        {
            Number = await dbContext.NextCarNumberAsync(now.Year, cancellationToken),
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Source = request.Source,
            Severity = request.Severity,
            Plant = request.Plant.Trim(),
            Line = NormalizeOptional(request.Line),
            PartNumber = NormalizeOptional(request.PartNumber),
            InitiatorId = initiatorId,
            Status = CarStatus.Draft,
            CreatedAt = now
        };

        dbContext.CorrectiveActions.Add(car);
        dbContext.CarHistory.Add(new CarHistory
        {
            CarId = car.Id,
            Timestamp = now,
            UserId = initiatorId,
            Action = "Created",
            ToStatus = CarStatus.Draft
        });
        dbContext.CreateIdempotency.Add(new CarCreateIdempotency
        {
            UserId = initiatorId,
            Key = idempotencyKey,
            RequestHash = requestHash,
            CarId = car.Id,
            CreatedAt = now
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ToDetailsResponseAsync(car, cancellationToken);
    }

    public async Task<CarDetailsResponse> UpdateCarAsync(
        Guid id,
        UpdateCarRequest request,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken)
    {
        var car = await dbContext.CorrectiveActions
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (car is null)
        {
            throw CarApiException.NotFound();
        }

        var expectedVersion = ParseRowVersion(request.RowVersion);
        if (!car.RowVersion.SequenceEqual(expectedVersion))
        {
            throw ConcurrencyConflict();
        }

        ValidateChoiceValues(request.Source, request.Severity);
        var isApprover = roles.Contains(CarRole.Approver);
        var isInitiator = roles.Contains(CarRole.Initiator)
            && string.Equals(car.InitiatorId, userId, StringComparison.Ordinal);
        var isAssignedOwner = roles.Contains(CarRole.Owner)
            && string.Equals(car.OwnerId, userId, StringComparison.Ordinal);
        var canEditDraft = car.Status == CarStatus.Draft && isInitiator;
        var canEditWorkFields = isAssignedOwner || isApprover;
        var auditEntries = new List<CarHistory>();
        var now = timeProvider.GetUtcNow();
        string? previousOwnerId = null;
        CarHistory? ownerReassignmentHistory = null;

        Set(car.Id, nameof(car.Title), car.Title, request.Title.Trim(), value => car.Title = value,
            canEditDraft, auditEntries, userId, now);
        Set(car.Id, nameof(car.Description), car.Description, request.Description.Trim(),
            value => car.Description = value, canEditDraft, auditEntries, userId, now);
        Set(car.Id, nameof(car.Source), car.Source, request.Source, value => car.Source = value,
            canEditDraft, auditEntries, userId, now);
        Set(car.Id, nameof(car.Severity), car.Severity, request.Severity, value => car.Severity = value,
            canEditDraft, auditEntries, userId, now);
        Set(car.Id, nameof(car.Plant), car.Plant, request.Plant.Trim(), value => car.Plant = value,
            canEditDraft, auditEntries, userId, now);
        Set(car.Id, nameof(car.Line), car.Line, NormalizeOptional(request.Line), value => car.Line = value,
            canEditDraft, auditEntries, userId, now);
        Set(car.Id, nameof(car.PartNumber), car.PartNumber, NormalizeOptional(request.PartNumber),
            value => car.PartNumber = value, canEditDraft, auditEntries, userId, now);

        var canReassignOwner = car.Status is not CarStatus.Draft and not CarStatus.Closed and not CarStatus.Cancelled
            && isApprover;
        if (!string.Equals(car.OwnerId, request.OwnerId, StringComparison.Ordinal))
        {
            if (request.OwnerId is null && car.Status != CarStatus.Draft)
            {
                throw CarApiException.BadRequest("An active CAR must have an assigned owner.", "OwnerId");
            }

            if (car.Status == CarStatus.Draft && canEditDraft)
            {
                await ValidateAssignedRoleAsync(request.OwnerId, "Car.Owner", cancellationToken);
                previousOwnerId = car.OwnerId;
                ownerReassignmentHistory = RecordChange(
                    auditEntries,
                    car.Id,
                    userId,
                    now,
                    nameof(car.OwnerId),
                    car.OwnerId,
                    request.OwnerId);
                car.OwnerId = request.OwnerId;
            }
            else if (canReassignOwner)
            {
                await ValidateAssignedRoleAsync(request.OwnerId, "Car.Owner", cancellationToken);
                previousOwnerId = car.OwnerId;
                ownerReassignmentHistory = RecordChange(
                    auditEntries,
                    car.Id,
                    userId,
                    now,
                    nameof(car.OwnerId),
                    car.OwnerId,
                    request.OwnerId);
                car.OwnerId = request.OwnerId;
            }
            else
            {
                throw PermissionOrFieldError(canEditDraft || canEditWorkFields);
            }
        }

        if (!string.Equals(car.ApproverId, request.ApproverId, StringComparison.Ordinal))
        {
            if (!canEditDraft)
            {
                throw PermissionOrFieldError(canEditWorkFields);
            }

            await ValidateAssignedRoleAsync(request.ApproverId, "Car.Approver", cancellationToken);
        }

        Set(car.Id, nameof(car.ApproverId), car.ApproverId, request.ApproverId,
            value => car.ApproverId = value, canEditDraft, auditEntries, userId, now);
        Set(car.Id, nameof(car.DueDate), car.DueDate, request.DueDate,
            value => car.DueDate = value, canEditDraft, auditEntries, userId, now);

        var containmentEditable = car.Status == CarStatus.Containment && canEditWorkFields;
        var rootCauseEditable = car.Status == CarStatus.RootCauseAnalysis && canEditWorkFields;
        var correctiveActionEditable = car.Status == CarStatus.CorrectiveAction && canEditWorkFields;
        var verificationEditable = car.Status == CarStatus.Verification && isApprover;
        Set(car.Id, nameof(car.ContainmentAction), car.ContainmentAction, NormalizeOptional(request.ContainmentAction),
            value => car.ContainmentAction = value, containmentEditable, auditEntries, userId, now);
        Set(car.Id, nameof(car.RootCause), car.RootCause, NormalizeOptional(request.RootCause),
            value => car.RootCause = value, rootCauseEditable, auditEntries, userId, now);
        Set(car.Id, nameof(car.CorrectiveActionPlan), car.CorrectiveActionPlan,
            NormalizeOptional(request.CorrectiveActionPlan),
            value => car.CorrectiveActionPlan = value, correctiveActionEditable, auditEntries, userId, now);
        Set(car.Id, nameof(car.VerificationNotes), car.VerificationNotes,
            NormalizeOptional(request.VerificationNotes),
            value => car.VerificationNotes = value, verificationEditable, auditEntries, userId, now);

        dbContext.CarHistory.AddRange(auditEntries);
        if (ownerReassignmentHistory is not null)
        {
            var targets = notificationRules.ForOwnerReassignment(
                car.Id,
                previousOwnerId,
                car.OwnerId,
                ownerReassignmentHistory.Id);
            AddNotifications(car, targets, now);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ConcurrencyConflict();
        }

        return await ToDetailsResponseAsync(car, cancellationToken);
    }

    public async Task<CarDetailsResponse> TransitionAsync(
        Guid id,
        TransitionCarRequest request,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken)
    {
        var car = await dbContext.CorrectiveActions
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (car is null)
        {
            throw CarApiException.NotFound();
        }

        var actorRoles = roles.ToHashSet();
        var actor = new CarActor(userId, actorRoles);
        var approverIds = await dbContext.UserRoles.AsNoTracking()
            .Where(role => role.Role == "Car.Approver")
            .Select(role => role.UserId)
            .ToHashSetAsync(cancellationToken);
        var decision = workflow.Evaluate(
            car,
            request.ToStatus,
            new CarWorkflowContext(actor, approverIds),
            request.Comment);

        if (!decision.IsAllowed)
        {
            if (decision.ErrorCode == "forbidden")
            {
                throw CarApiException.Forbidden();
            }

            if (decision.ErrorCode == "invalid_transition")
            {
                throw CarApiException.Conflict(decision.ErrorMessage ?? "The transition is not allowed.");
            }

            throw CarApiException.BadRequest(
                decision.ErrorMessage ?? "The transition requirements were not met.",
                decision.Field);
        }

        var fromStatus = car.Status;
        var now = timeProvider.GetUtcNow();
        car.Status = request.ToStatus;
        if (request.ToStatus == CarStatus.Closed)
        {
            car.ClosedAt = now;
        }
        else if (request.ToStatus == CarStatus.Cancelled)
        {
            car.CancellationComment = request.Comment!.Trim();
        }

        var transitionHistory = new CarHistory
        {
            CarId = car.Id,
            Timestamp = now,
            UserId = userId,
            Action = "Transition",
            FromStatus = fromStatus,
            ToStatus = request.ToStatus,
            Comment = NormalizeOptional(request.Comment)
        };
        dbContext.CarHistory.Add(transitionHistory);
        var notificationTargets = notificationRules.ForTransition(
            car,
            fromStatus,
            request.ToStatus,
            transitionHistory.Id);
        AddNotifications(car, notificationTargets, now);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ConcurrencyConflict();
        }

        return await ToDetailsResponseAsync(car, cancellationToken);
    }

    private async Task ValidateAssignedRoleAsync(
        string? userId,
        string requiredRole,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        var hasRole = await dbContext.UserRoles.AsNoTracking()
            .AnyAsync(role => role.UserId == userId && role.Role == requiredRole, cancellationToken);
        if (!hasRole)
        {
            throw CarApiException.BadRequest(
                $"The assigned user must hold the {requiredRole} role.",
                requiredRole == "Car.Owner" ? "OwnerId" : "ApproverId");
        }
    }

    private async Task<CarDetailsResponse> ToDetailsResponseAsync(
        CorrectiveAction car,
        CancellationToken cancellationToken)
    {
        var history = await dbContext.CarHistory.AsNoTracking()
            .Where(entry => entry.CarId == car.Id)
            .OrderByDescending(entry => entry.Timestamp)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => new CarHistoryResponse(
                entry.Timestamp,
                entry.UserId,
                entry.Action,
                entry.FromStatus,
                entry.ToStatus,
                entry.Field,
                entry.OldValue,
                entry.NewValue,
                entry.Comment))
            .ToListAsync(cancellationToken);

        return new CarDetailsResponse(
            car.Id,
            car.Number,
            car.Title,
            car.Description,
            car.Source,
            car.Severity,
            car.Plant,
            car.Line,
            car.PartNumber,
            car.InitiatorId,
            car.OwnerId,
            car.ApproverId,
            car.DueDate,
            car.ContainmentAction,
            car.RootCause,
            car.CorrectiveActionPlan,
            car.VerificationNotes,
            car.Status,
            car.CreatedAt,
            car.ClosedAt,
            car.CancellationComment,
            Convert.ToBase64String(car.RowVersion),
            history);
    }

    private static IQueryable<CorrectiveAction> OverdueCars(
        IQueryable<CorrectiveAction> cars,
        DateOnly today) =>
        cars.Where(car =>
            car.DueDate < today
            && car.Status != CarStatus.Closed
            && car.Status != CarStatus.Cancelled);

    private DateOnly Today() =>
        DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

    private static void ValidateChoiceValues(CarSource source, CarSeverity severity)
    {
        if (!Enum.IsDefined(source) || source == CarSource.Unspecified)
        {
            throw CarApiException.BadRequest("A valid source is required.", "Source");
        }

        if (!Enum.IsDefined(severity) || severity == CarSeverity.Unspecified)
        {
            throw CarApiException.BadRequest("A valid severity is required.", "Severity");
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static byte[] ParseRowVersion(string rowVersion)
    {
        try
        {
            return Convert.FromBase64String(rowVersion);
        }
        catch (FormatException)
        {
            throw CarApiException.BadRequest("RowVersion must be valid Base64.", nameof(UpdateCarRequest.RowVersion));
        }
    }

    private static CarApiException ConcurrencyConflict() =>
        CarApiException.Conflict("This CAR changed; reload it and retry your update.");

    private static CarApiException PermissionOrFieldError(bool hasEditRole) =>
        hasEditRole
            ? CarApiException.BadRequest("The field cannot be edited in the CAR's current status.")
            : CarApiException.Forbidden();

    private static void Set<T>(
        Guid carId,
        string field,
        T currentValue,
        T newValue,
        Action<T> assign,
        bool allowed,
        ICollection<CarHistory> auditEntries,
        string userId,
        DateTimeOffset timestamp)
    {
        if (EqualityComparer<T>.Default.Equals(currentValue, newValue))
        {
            return;
        }

        if (!allowed)
        {
            throw PermissionOrFieldError(hasEditRole: false);
        }

        RecordChange(auditEntries, carId, userId, timestamp, field, currentValue, newValue);
        assign(newValue);
    }

    private void AddNotifications(
        CorrectiveAction car,
        IReadOnlyList<NotificationTarget> targets,
        DateTimeOffset timestamp)
    {
        if (targets.Count == 0)
        {
            return;
        }

        var baseUrl = (configuration["Car:BaseUrl"] ?? "http://localhost:5146").TrimEnd('/');
        foreach (var target in targets)
        {
            var payload = new CarNotificationPayload(
                car.Number,
                car.Title,
                car.Severity,
                car.Status,
                car.DueDate,
                target.WhatChanged,
                $"{baseUrl}/cars/{car.Id:D}");
            dbContext.NotificationOutbox.Add(new NotificationOutbox
            {
                CarId = car.Id,
                EventType = target.EventType,
                Channel = target.Channel,
                Recipient = target.RecipientKey,
                PayloadJson = JsonSerializer.Serialize(payload, NotificationSerializerOptions),
                CreatedAt = timestamp,
                NextAttemptAt = timestamp,
                DedupKey = target.DedupKey
            });
        }

    }

    private static CarHistory RecordChange<T>(
        ICollection<CarHistory> entries,
        Guid carId,
        string userId,
        DateTimeOffset timestamp,
        string field,
        T oldValue,
        T newValue)
    {
        var history = new CarHistory
        {
            CarId = carId,
            Timestamp = timestamp,
            UserId = userId,
            Action = "FieldChanged",
            Field = field,
            OldValue = ConvertAuditValue(oldValue),
            NewValue = ConvertAuditValue(newValue)
        };
        entries.Add(history);
        return history;
    }

    private static string? ConvertAuditValue<T>(T value) => value switch
    {
        null => null,
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Enum enumValue => enumValue.ToString(),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };
}
