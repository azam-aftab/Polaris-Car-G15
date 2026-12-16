using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Car.Infrastructure.Persistence;

public sealed class CarDesignTimeDbContextFactory : IDesignTimeDbContextFactory<CarDbContext>
{
    public CarDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CarDbContext>()
            .UseSqlServer(
                "Server=(localdb)\\MSSQLLocalDB;Database=Car;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;

        return new CarDbContext(options);
    }
}
