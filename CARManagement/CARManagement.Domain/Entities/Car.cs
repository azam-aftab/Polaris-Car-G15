using CARManagement.Domain.Common;

namespace CARManagement.Domain.Entities;

public class Car : BaseEntity
{
    public string CarNumber { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public Guid OwnerId { get; set; }

    public Guid ApproverId { get; set; }

    public DateTime DueDate { get; set; }
}