using CARManagement.Domain.Entities;

namespace CARManagement.Infrastructure.Authentication;

public interface IJwtService
{
    string GenerateToken(User user);

    DateTime GetExpiryUtc();
}
