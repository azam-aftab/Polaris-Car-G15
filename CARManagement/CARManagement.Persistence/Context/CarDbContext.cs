using CARManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;


namespace CARManagement.Persistence.Context;

public class CarDbContext : DbContext
{
    public CarDbContext(
        DbContextOptions<CarDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<Car> Cars => Set<Car>();

    public DbSet<CARManagement.Domain.Entities.Attachment> Attachments
    => Set<CARManagement.Domain.Entities.Attachment>();

    public DbSet<AuditLog> AuditLogs
        => Set<AuditLog>();

    public DbSet<Notification> Notifications
        => Set<Notification>();
}
