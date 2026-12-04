namespace CARManagement.API.DTOs.Auth;

public class SignUpRequest
{
    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public string Plant { get; set; } = string.Empty;
}
