using CARManagement.Domain.Common;

namespace CARManagement.Domain.Entities;

public class Attachment : BaseEntity
{
    public Guid CarId { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;

    public string StoredFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public string UploadedBy { get; set; } = string.Empty;
}