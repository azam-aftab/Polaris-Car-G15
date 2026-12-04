namespace CARManagement.API.DTOs.Cars;

public class CreateCarRequest
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public string Plant { get; set; } = string.Empty;

    public string Line { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public string AssignedOwnerId { get; set; } = string.Empty;

    public DateTime DueDate { get; set; }
}