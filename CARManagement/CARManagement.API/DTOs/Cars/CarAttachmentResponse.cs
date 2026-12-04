namespace CARManagement.API.DTOs.Cars;

public class CarAttachmentResponse
{
    public string Id { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public double SizeMb { get; set; }

    public DateTime UploadedAt { get; set; }

    public string UploadedBy { get; set; } = string.Empty;
}
