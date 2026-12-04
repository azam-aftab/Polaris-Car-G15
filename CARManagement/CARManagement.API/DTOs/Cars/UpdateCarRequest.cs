namespace CARManagement.API.DTOs.Cars;

public class UpdateCarRequest
{
    public string RootCause { get; set; } = string.Empty;

    public string CorrectiveAction { get; set; } = string.Empty;

    public string ValidationPlan { get; set; } = string.Empty;

    public string ClosureNotes { get; set; } = string.Empty;
}
