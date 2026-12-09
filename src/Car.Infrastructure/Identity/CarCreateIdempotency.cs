namespace Car.Infrastructure.Identity;

public sealed class CarCreateIdempotency
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public Guid CarId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
