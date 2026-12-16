using Car.Domain.Workflow;
using Car.Web.Contracts;

namespace Car.Web.Services;

public interface IAttachmentService
{
    Task EnsureCanUploadAsync(
        Guid carId,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AttachmentResponse>> AddAsync(
        Guid carId,
        string userId,
        IReadOnlySet<CarRole> roles,
        IReadOnlyList<PendingAttachment> attachments,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AttachmentResponse>> ListAsync(
        Guid carId,
        CancellationToken cancellationToken);

    Task<AttachmentDownload> GetAsync(
        Guid carId,
        Guid attachmentId,
        CancellationToken cancellationToken);

    Task RemoveAsync(
        Guid carId,
        Guid attachmentId,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken);
}
