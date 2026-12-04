namespace CARManagement.API.DTOs.Cars;

public class DashboardSummaryResponse
{
    public Dictionary<string, int> SeverityCounts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public int OverdueCount { get; set; }

    public int Total { get; set; }
}
