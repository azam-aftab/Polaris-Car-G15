namespace Car.Infrastructure.Attachments;

public interface IAttachmentStore
{
    Task<StoredAttachment> SaveAsync(
        Guid carId,
        Guid attachmentId,
        string extension,
        Stream content,
        CancellationToken cancellationToken);

    Task<Stream> OpenReadAsync(
        Guid carId,
        Guid attachmentId,
        CancellationToken cancellationToken);

    Task DeleteAsync(Guid carId, Guid attachmentId, CancellationToken cancellationToken);
}

public sealed record StoredAttachment(string StoredName, long SizeBytes, string Sha256);

public sealed class AttachmentTooLargeException()
    : Exception("An attachment cannot exceed 25 MB.");

public sealed class InvalidAttachmentContentException(string message)
    : Exception(message);
