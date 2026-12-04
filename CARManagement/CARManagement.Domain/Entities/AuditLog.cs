using CARManagement.Domain.Common;

namespace CARManagement.Domain.Entities;

public class AuditLog : BaseEntity
{
    public Guid CarId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string OldValue { get; set; } = string.Empty;

    public string NewValue { get; set; } = string.Empty;

    public string CreatedBy { get; set; } = string.Empty;
}