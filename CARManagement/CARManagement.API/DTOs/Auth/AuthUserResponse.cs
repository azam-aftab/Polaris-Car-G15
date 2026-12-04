namespace CARManagement.API.DTOs.Auth;

public class AuthUserResponse
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Plant { get; set; } = string.Empty;

    public List<string> Roles { get; set; } = [];
}
