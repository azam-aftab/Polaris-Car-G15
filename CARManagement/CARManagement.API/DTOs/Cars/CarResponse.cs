namespace CARManagement.API.DTOs.Cars;

public class CarResponse
{
    public Guid Id { get; set; }

    public string CarNumber { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string Plant { get; set; } = string.Empty;

    public string Line { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public DateTime DueDate { get; set; }

    public DateTime CreatedOn { get; set; }
}