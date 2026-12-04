namespace CARManagement.API.DTOs.Cars;

public class CarSearchResponse
{
    public List<CarResponse> Items { get; set; } = [];

    public int Total { get; set; }

    public List<string> AvailablePlants { get; set; } = [];

    public List<UserResponse> Owners { get; set; } = [];
}
