using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskEntity = MediTrack.Api.Models.Task;

namespace MediTrack.Api.Data.Configurations;

public sealed class TaskConfiguration : IEntityTypeConfiguration<TaskEntity>
{
    public void Configure(EntityTypeBuilder<TaskEntity> task)
    {
        task.ToTable("Tasks", table =>
        {
            table.HasCheckConstraint(
                "CK_Tasks_Status",
                "\"Status\" IN ('Scheduled', 'Cancelled')");
            table.HasCheckConstraint(
                "CK_Tasks_CancellationFields",
                "(\"Status\" = 'Scheduled' AND \"CancelledAtUtc\" IS NULL AND \"CancelledByUserId\" IS NULL AND \"CancelReason\" IS NULL) OR (\"Status\" = 'Cancelled' AND \"CancelledAtUtc\" IS NOT NULL AND \"CancelledByUserId\" IS NOT NULL AND \"CancelReason\" IS NOT NULL AND length(trim(\"CancelReason\")) > 0)");
        });

        task.HasKey(entity => entity.Id);
        task.Property(entity => entity.CompanyId).IsRequired();
        task.Property(entity => entity.RepresentativeId)
            .IsRequired();
        task.Property(entity => entity.CustomerId).IsRequired();
        task.Property(entity => entity.ScheduledDate)
            .HasColumnType("date")
            .IsRequired();
        task.Property(entity => entity.Status)
            .HasMaxLength(20)
            .IsRequired();
        task.Property(entity => entity.CreatedByUserId)
            .IsRequired();
        task.Property(entity => entity.CreatedAtUtc).IsRequired();
        task.Property(entity => entity.UpdatedAtUtc).IsRequired();
        task.Property(entity => entity.CancelledByUserId);
        task.Property(entity => entity.CancelReason).HasMaxLength(500);
        task.Property(entity => entity.Version).IsRowVersion();

        task.HasAlternateKey(entity => new { entity.CompanyId, entity.Id });

        task.HasOne<Company>()
            .WithMany()
            .HasForeignKey(entity => entity.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        task.HasOne<Representative>()
            .WithMany()
            .HasForeignKey(entity => entity.RepresentativeId)
            .OnDelete(DeleteBehavior.NoAction);

        task.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.CustomerId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        task.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entity => entity.CreatedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        task.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entity => entity.CancelledByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        task.HasIndex(entity => new
        {
            entity.CompanyId,
            entity.RepresentativeId,
            entity.ScheduledDate
        });

        task.HasIndex(entity => new
        {
            entity.CompanyId,
            entity.ScheduledDate,
            entity.Status
        });
    }
}
