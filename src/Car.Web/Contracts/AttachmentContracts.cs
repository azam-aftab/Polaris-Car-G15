namespace Car.Web.Contracts;

/// <summary>Attachment metadata returned by the CAR API.</summary>
public sealed record AttachmentResponse(
    Guid Id,
    string FileName,
    long SizeBytes,
    string ContentType,
    string UploadedBy,
    DateTimeOffset UploadedAt);

public sealed record PendingAttachment(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    string StoredName);

public sealed record AttachmentDownload(Stream Content, string FileName, string ContentType);
