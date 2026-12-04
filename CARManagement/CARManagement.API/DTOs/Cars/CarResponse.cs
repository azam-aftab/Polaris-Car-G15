namespace CARManagement.API.DTOs.Cars;

public class CarResponse
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string Plant { get; set; } = string.Empty;

    public string Line { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public string AssignedOwnerId { get; set; } = string.Empty;

    public string InitiatorId { get; set; } = string.Empty;

    public string RootCause { get; set; } = string.Empty;

    public string CorrectiveAction { get; set; } = string.Empty;

    public string ValidationPlan { get; set; } = string.Empty;

    public string ClosureNotes { get; set; } = string.Empty;

    public List<CarAttachmentResponse> Attachments { get; set; } = [];

    public List<CarHistoryResponse> History { get; set; } = [];

    public DateTime DueDate { get; set; }

    public DateTime CreatedAt { get; set; }
}