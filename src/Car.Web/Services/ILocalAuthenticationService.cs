using Car.Web.Contracts;

namespace Car.Web.Services;

public interface ILocalAuthenticationService
{
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}

public interface IJwtTokenIssuer
{
    LoginResponse IssueToken(Car.Infrastructure.Identity.CarUser user, IReadOnlyList<string> roles);
}
