using CARManagement.Domain.Common;

namespace CARManagement.Domain.Entities;

public class Car : BaseEntity
{
    public string CarNumber { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public string Plant { get; set; } = string.Empty;

    public string Line { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public Guid OwnerId { get; set; }

    public Guid ApproverId { get; set; }

    public Guid InitiatorId { get; set; }

    public DateTime DueDate { get; set; }

    public string RootCause { get; set; } = string.Empty;

    public string CorrectiveAction { get; set; } = string.Empty;

    public string ValidationPlan { get; set; } = string.Empty;

    public string ClosureNotes { get; set; } = string.Empty;

    public List<Attachment> Attachments { get; set; } = [];

    public List<AuditLog> History { get; set; } = [];
}