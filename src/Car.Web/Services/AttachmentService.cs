using System.Data;
using Car.Domain.Entities;
using Car.Domain.Workflow;
using Car.Infrastructure.Attachments;
using Car.Infrastructure.Persistence;
using Car.Web.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Car.Web.Services;

public sealed class AttachmentService(
    CarDbContext dbContext,
    IAttachmentStore attachmentStore,
    TimeProvider timeProvider) : IAttachmentService
{
    private const int MaxAttachmentsPerCar = 20;

    public async Task EnsureCanUploadAsync(
        Guid carId,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken)
    {
        var car = await dbContext.CorrectiveActions.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == carId, cancellationToken);
        if (car is null)
        {
            throw CarApiException.NotFound();
        }

        EnsureEditable(car.Status);
        EnsureCanAdd(car, userId, roles);

        var existingCount = await dbContext.CarAttachments
            .CountAsync(attachment => attachment.CarId == carId, cancellationToken);
        if (existingCount >= MaxAttachmentsPerCar)
        {
            throw CarApiException.Conflict("A CAR cannot contain more than 20 attachments.");
        }
    }

    public async Task<IReadOnlyList<AttachmentResponse>> AddAsync(
        Guid carId,
        string userId,
        IReadOnlySet<CarRole> roles,
        IReadOnlyList<PendingAttachment> attachments,
        CancellationToken cancellationToken)
    {
        if (attachments.Count == 0)
        {
            throw CarApiException.BadRequest("At least one file is required.");
        }

        if (attachments.Count > MaxAttachmentsPerCar)
        {
            throw CarApiException.Conflict("A CAR cannot contain more than 20 attachments.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var car = await dbContext.CorrectiveActions
            .SingleOrDefaultAsync(candidate => candidate.Id == carId, cancellationToken);
        if (car is null)
        {
            throw CarApiException.NotFound();
        }

        EnsureEditable(car.Status);
        EnsureCanAdd(car, userId, roles);

        var existingCount = await dbContext.CarAttachments
            .CountAsync(attachment => attachment.CarId == carId, cancellationToken);
        if (existingCount + attachments.Count > MaxAttachmentsPerCar)
        {
            throw CarApiException.Conflict("A CAR cannot contain more than 20 attachments.");
        }

        var now = timeProvider.GetUtcNow();
        foreach (var attachment in attachments)
        {
            dbContext.CarAttachments.Add(new CarAttachment
            {
                Id = attachment.Id,
                CarId = carId,
                FileName = attachment.FileName,
                ContentType = attachment.ContentType,
                SizeBytes = attachment.SizeBytes,
                Sha256 = attachment.Sha256,
                StoredName = attachment.StoredName,
                UploadedBy = userId,
                UploadedAt = now
            });
            dbContext.CarHistory.Add(new CarHistory
            {
                CarId = carId,
                Timestamp = now,
                UserId = userId,
                Action = "AttachmentAdded",
                Field = "Attachment",
                NewValue = attachment.FileName,
                Comment = $"{attachment.SizeBytes} bytes; SHA-256 {attachment.Sha256}"
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return attachments
            .Select(attachment => new AttachmentResponse(
                attachment.Id,
                attachment.FileName,
                attachment.SizeBytes,
                attachment.ContentType,
                userId,
                now))
            .ToArray();
    }

    public async Task<IReadOnlyList<AttachmentResponse>> ListAsync(
        Guid carId,
        CancellationToken cancellationToken)
    {
        var carExists = await dbContext.CorrectiveActions.AsNoTracking()
            .AnyAsync(car => car.Id == carId, cancellationToken);
        if (!carExists)
        {
            throw CarApiException.NotFound();
        }

        return await dbContext.CarAttachments.AsNoTracking()
            .Where(attachment => attachment.CarId == carId && attachment.DeletedAt == null)
            .OrderByDescending(attachment => attachment.UploadedAt)
            .Select(attachment => new AttachmentResponse(
                attachment.Id,
                attachment.FileName,
                attachment.SizeBytes,
                attachment.ContentType,
                attachment.UploadedBy,
                attachment.UploadedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<AttachmentDownload> GetAsync(
        Guid carId,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var attachment = await dbContext.CarAttachments.AsNoTracking()
            .SingleOrDefaultAsync(
                candidate => candidate.CarId == carId
                    && candidate.Id == attachmentId
                    && candidate.DeletedAt == null,
                cancellationToken);
        if (attachment is null)
        {
            throw CarApiException.NotFound();
        }

        var content = await attachmentStore.OpenReadAsync(carId, attachmentId, cancellationToken);
        return new AttachmentDownload(content, attachment.FileName, attachment.ContentType);
    }

    public async Task RemoveAsync(
        Guid carId,
        Guid attachmentId,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var car = await dbContext.CorrectiveActions
            .SingleOrDefaultAsync(candidate => candidate.Id == carId, cancellationToken);
        var attachment = await dbContext.CarAttachments
            .SingleOrDefaultAsync(
                candidate => candidate.CarId == carId
                    && candidate.Id == attachmentId
                    && candidate.DeletedAt == null,
                cancellationToken);
        if (car is null || attachment is null)
        {
            throw CarApiException.NotFound();
        }

        EnsureEditable(car.Status);
        if (!roles.Contains(CarRole.Approver)
            && !string.Equals(attachment.UploadedBy, userId, StringComparison.Ordinal))
        {
            throw CarApiException.Forbidden();
        }

        var now = timeProvider.GetUtcNow();
        attachment.DeletedBy = userId;
        attachment.DeletedAt = now;
        dbContext.CarHistory.Add(new CarHistory
        {
            CarId = carId,
            Timestamp = now,
            UserId = userId,
            Action = "AttachmentRemoved",
            Field = "Attachment",
            OldValue = attachment.FileName
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static void EnsureCanAdd(
        CorrectiveAction car,
        string userId,
        IReadOnlySet<CarRole> roles)
    {
        var isInitiator = roles.Contains(CarRole.Initiator)
            && string.Equals(car.InitiatorId, userId, StringComparison.Ordinal);
        var isAssignedOwner = roles.Contains(CarRole.Owner)
            && string.Equals(car.OwnerId, userId, StringComparison.Ordinal);
        if (!isInitiator && !isAssignedOwner && !roles.Contains(CarRole.Approver))
        {
            throw CarApiException.Forbidden();
        }
    }

    private static void EnsureEditable(CarStatus status)
    {
        if (status is CarStatus.Closed or CarStatus.Cancelled)
        {
            throw CarApiException.Forbidden();
        }
    }
}
