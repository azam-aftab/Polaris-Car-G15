using Car.Domain.Entities;
using Car.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace Car.Infrastructure.Persistence;

public sealed class CarDbContext(DbContextOptions<CarDbContext> options) : DbContext(options)
{
    public DbSet<CorrectiveAction> CorrectiveActions => Set<CorrectiveAction>();
    public DbSet<CarAttachment> CarAttachments => Set<CarAttachment>();
    public DbSet<CarHistory> CarHistory => Set<CarHistory>();
    public DbSet<NotificationOutbox> NotificationOutbox => Set<NotificationOutbox>();
    public DbSet<CarUser> Users => Set<CarUser>();
    public DbSet<CarUserRole> UserRoles => Set<CarUserRole>();
    public DbSet<CarCreateIdempotency> CreateIdempotency => Set<CarCreateIdempotency>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>("CarNumberSequence", schema: "dbo")
            .StartsAt(21)
            .IncrementsBy(1);

        modelBuilder.Entity<CorrectiveAction>(entity =>
        {
            entity.ToTable("CorrectiveActions");
            entity.HasKey(car => car.Id);
            entity.Property(car => car.Number).HasMaxLength(13).IsRequired();
            entity.HasIndex(car => car.Number).IsUnique();
            entity.Property(car => car.RowVersion).IsRowVersion();
            entity.Property(car => car.Title).HasMaxLength(200);
            entity.Property(car => car.Description).HasMaxLength(4_000);
            entity.Property(car => car.Plant).HasMaxLength(200);
            entity.Property(car => car.Line).HasMaxLength(200);
            entity.Property(car => car.PartNumber).HasMaxLength(100);
            entity.Property(car => car.InitiatorId).HasMaxLength(320);
            entity.Property(car => car.OwnerId).HasMaxLength(320);
            entity.Property(car => car.ApproverId).HasMaxLength(320);
            entity.Property(car => car.CancellationComment).HasMaxLength(4_000);
            entity.HasIndex(car => car.Status);
            entity.HasIndex(car => car.DueDate);
            entity.HasIndex(car => car.OwnerId);
            entity.HasIndex(car => car.Plant);
        });

        modelBuilder.Entity<CarAttachment>(entity =>
        {
            entity.ToTable("CarAttachments");
            entity.HasKey(attachment => attachment.Id);
            entity.Property(attachment => attachment.FileName).HasMaxLength(255).IsRequired();
            entity.Property(attachment => attachment.ContentType).HasMaxLength(127).IsRequired();
            entity.Property(attachment => attachment.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(attachment => attachment.StoredName).HasMaxLength(100).IsRequired();
            entity.Property(attachment => attachment.UploadedBy).HasMaxLength(320).IsRequired();
            entity.Property(attachment => attachment.DeletedBy).HasMaxLength(320);
            entity.HasIndex(attachment => attachment.CarId);
            entity.HasOne<CorrectiveAction>()
                .WithMany()
                .HasForeignKey(attachment => attachment.CarId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CarHistory>(entity =>
        {
            entity.ToTable("CarHistory", table => table.HasTrigger("TR_CarHistory_AppendOnly"));
            entity.HasKey(history => history.Id);
            entity.Property(history => history.UserId).HasMaxLength(320).IsRequired();
            entity.Property(history => history.Action).HasMaxLength(100).IsRequired();
            entity.Property(history => history.Field).HasMaxLength(200);
            entity.Property(history => history.Comment).HasMaxLength(4_000);
            entity.HasIndex(history => new { history.CarId, history.Timestamp });
            entity.HasOne<CorrectiveAction>()
                .WithMany()
                .HasForeignKey(history => history.CarId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<NotificationOutbox>(entity =>
        {
            entity.ToTable("NotificationOutbox");
            entity.HasKey(outbox => outbox.Id);
            entity.Property(outbox => outbox.EventType).HasMaxLength(100).IsRequired();
            entity.Property(outbox => outbox.Recipient).HasMaxLength(320).IsRequired();
            entity.Property(outbox => outbox.DedupKey).HasMaxLength(500).IsRequired();
            entity.HasIndex(outbox => outbox.DedupKey).IsUnique();
            entity.HasIndex(outbox => new { outbox.SentAt, outbox.NextAttemptAt });
            entity.HasOne<CorrectiveAction>()
                .WithMany()
                .HasForeignKey(outbox => outbox.CarId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CarUser>(entity =>
        {
            entity.ToTable("CarUsers");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Id).HasMaxLength(320);
            entity.Property(user => user.UserName).HasMaxLength(320).IsRequired();
            entity.Property(user => user.DisplayName).HasMaxLength(200).IsRequired();
            entity.Property(user => user.Email).HasMaxLength(320).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(512);
            entity.HasIndex(user => user.Email).IsUnique();
        });

        modelBuilder.Entity<CarCreateIdempotency>(entity =>
        {
            entity.ToTable("CarCreateIdempotency");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.UserId).HasMaxLength(320).IsRequired();
            entity.Property(record => record.Key).HasMaxLength(200).IsRequired();
            entity.Property(record => record.RequestHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(record => new { record.UserId, record.Key }).IsUnique();
            entity.HasOne<CorrectiveAction>()
                .WithMany()
                .HasForeignKey(record => record.CarId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CarUserRole>(entity =>
        {
            entity.ToTable("CarUserRoles");
            entity.HasKey(role => new { role.UserId, role.Role });
            entity.Property(role => role.UserId).HasMaxLength(320);
            entity.Property(role => role.Role).HasMaxLength(100);
            entity.HasOne<CarUser>()
                .WithMany()
                .HasForeignKey(role => role.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    public override int SaveChanges() => SaveChanges(acceptAllChangesOnSuccess: true);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateAuditInvariants();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ValidateAuditInvariants();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public async Task<string> NextCarNumberAsync(int year, CancellationToken cancellationToken = default)
    {
        var connection = Database.GetDbConnection();
        var shouldCloseConnection = connection.State != ConnectionState.Open;
        if (shouldCloseConnection)
        {
            await Database.OpenConnectionAsync(cancellationToken);
        }

        long value;
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT NEXT VALUE FOR [dbo].[CarNumberSequence];";
            command.Transaction = Database.CurrentTransaction?.GetDbTransaction();
            value = Convert.ToInt64(
                await command.ExecuteScalarAsync(cancellationToken),
                System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            if (shouldCloseConnection)
            {
                await Database.CloseConnectionAsync();
            }
        }

        return $"CAR-{year:D4}-{value:D4}";
    }

    private void ValidateAuditInvariants()
    {
        var changedCars = ChangeTracker.Entries<CorrectiveAction>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();

        if (changedCars.Any(entry => entry.State == EntityState.Deleted))
        {
            throw new InvalidOperationException("Corrective actions cannot be deleted.");
        }

        var changedCarIds = changedCars.Select(entry => entry.Entity.Id).ToHashSet();
        var changedAttachments = ChangeTracker.Entries<CarAttachment>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        if (changedAttachments.Any(entry => entry.State == EntityState.Deleted))
        {
            throw new InvalidOperationException("Attachments cannot be physically deleted.");
        }

        var historyEntries = ChangeTracker.Entries<CarHistory>().ToArray();

        if (historyEntries.Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("CAR history is append-only.");
        }

        var auditedCarIds = historyEntries
            .Where(entry => entry.State == EntityState.Added)
            .Select(entry => entry.Entity.CarId)
            .ToHashSet();

        var attachmentAuditCounts = historyEntries
            .Where(entry => entry.State == EntityState.Added
                && entry.Entity.Action is "AttachmentAdded" or "AttachmentRemoved")
            .GroupBy(entry => (entry.Entity.CarId, entry.Entity.Action))
            .ToDictionary(group => group.Key, group => group.Count());
        foreach (var attachment in changedAttachments)
        {
            var action = attachment.State switch
            {
                EntityState.Added => "AttachmentAdded",
                EntityState.Modified when IsAttachmentSoftDelete(attachment) => "AttachmentRemoved",
                _ => throw new InvalidOperationException(
                    "Attachment metadata is immutable; attachments may only be soft-deleted.")
            };
            var auditKey = (attachment.Entity.CarId, action);
            if (!attachmentAuditCounts.TryGetValue(auditKey, out var remainingAudits) || remainingAudits == 0)
            {
                throw new InvalidOperationException(
                    "Every attachment addition or removal must have a matching CAR history entry in the same save.");
            }

            attachmentAuditCounts[auditKey] = remainingAudits - 1;
        }

        if (!changedCarIds.IsSubsetOf(auditedCarIds))
        {
            throw new InvalidOperationException(
                "Every added or changed corrective action must have a new CAR history entry in the same save.");
        }
    }

    private static bool IsAttachmentSoftDelete(EntityEntry<CarAttachment> entry) =>
        entry.Property(attachment => attachment.DeletedAt).IsModified
        && entry.Property(attachment => attachment.DeletedBy).IsModified
        && entry.Property(attachment => attachment.DeletedAt).OriginalValue is null
        && entry.Entity.DeletedAt is not null
        && entry.Properties
            .Where(property => property.IsModified)
            .All(property => property.Metadata.Name is nameof(CarAttachment.DeletedAt)
                or nameof(CarAttachment.DeletedBy));
}
