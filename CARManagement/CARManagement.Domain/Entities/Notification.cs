using CARManagement.Domain.Common;

namespace CARManagement.Domain.Entities;

public class Notification : BaseEntity
{
    public Guid CarId { get; set; }

    public string ToEmail { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;
}