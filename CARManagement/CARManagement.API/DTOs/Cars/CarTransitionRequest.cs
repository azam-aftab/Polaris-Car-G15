namespace CARManagement.API.DTOs.Cars;

public class CarTransitionRequest
{
    public string TargetStatus { get; set; } = string.Empty;

    public string? Comment { get; set; }
}
