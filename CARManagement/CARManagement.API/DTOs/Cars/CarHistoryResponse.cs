namespace CARManagement.API.DTOs.Cars;

public class CarHistoryResponse
{
    public string Id { get; set; } = string.Empty;

    public DateTime Timestamp { get; set; }

    public string Actor { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;
}
