using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskEntity = MediTrack.Api.Models.Task;

namespace MediTrack.Api.Data.Configurations;

public sealed class VisitConfiguration : IEntityTypeConfiguration<Visit>
{
    public void Configure(EntityTypeBuilder<Visit> visit)
    {
        visit.ToTable("Visits", table =>
        {
            table.HasCheckConstraint(
                "CK_Visits_Status",
                "\"Status\" IN ('InProgress', 'Completed', 'Abandoned')");
            table.HasCheckConstraint(
                "CK_Visits_State",
                "(\"Status\" = 'InProgress' AND \"CompletedAtUtc\" IS NULL AND \"AbandonedAtUtc\" IS NULL AND \"AbandonedByUserId\" IS NULL AND \"AbandonReason\" IS NULL) OR (\"Status\" = 'Completed' AND \"CompletedAtUtc\" IS NOT NULL AND \"AbandonedAtUtc\" IS NULL AND \"AbandonedByUserId\" IS NULL AND \"AbandonReason\" IS NULL) OR (\"Status\" = 'Abandoned' AND \"CompletedAtUtc\" IS NULL AND \"AbandonedAtUtc\" IS NOT NULL AND \"AbandonedByUserId\" IS NOT NULL AND \"AbandonReason\" IS NOT NULL AND length(trim(\"AbandonReason\")) > 0)");
        });

        visit.HasKey(entity => entity.Id);
        visit.Property(entity => entity.CompanyId).IsRequired();
        visit.Property(entity => entity.TaskId).IsRequired();
        visit.Property(entity => entity.RepresentativeId).IsRequired();
        visit.Property(entity => entity.CustomerId).IsRequired();
        visit.Property(entity => entity.CustomerLatitude).HasPrecision(9, 6).IsRequired();
        visit.Property(entity => entity.CustomerLongitude).HasPrecision(9, 6).IsRequired();
        visit.Property(entity => entity.StartedAtUtc).IsRequired();
        visit.Property(entity => entity.CheckInLatitude).HasPrecision(9, 6).IsRequired();
        visit.Property(entity => entity.CheckInLongitude).HasPrecision(9, 6).IsRequired();
        visit.Property(entity => entity.CheckInAccuracyMeters).HasPrecision(9, 2).IsRequired();
        visit.Property(entity => entity.Status).HasMaxLength(20).IsRequired();
        visit.Property(entity => entity.CompletedAtUtc);
        visit.Property(entity => entity.AbandonedAtUtc);
        visit.Property(entity => entity.AbandonedByUserId);
        visit.Property(entity => entity.AbandonReason).HasMaxLength(500);
        visit.Property(entity => entity.Version).IsRowVersion();

        visit.HasAlternateKey(entity => new { entity.CompanyId, entity.Id });

        visit.HasOne<Company>()
            .WithMany()
            .HasForeignKey(entity => entity.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        visit.HasOne<TaskEntity>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.TaskId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        visit.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.CustomerId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        visit.HasOne<Representative>()
            .WithMany()
            .HasForeignKey(entity => entity.RepresentativeId)
            .OnDelete(DeleteBehavior.NoAction);

        visit.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entity => entity.AbandonedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        visit.HasIndex(
                entity => new { entity.CompanyId, entity.TaskId },
                "IX_Visits_CompanyId_TaskId")
            .IsUnique();
        visit.HasIndex(entity => new { entity.CompanyId, entity.CustomerId });
        visit.HasIndex(entity => entity.RepresentativeId, "IX_Visits_RepresentativeId");
        visit.HasIndex(entity => entity.AbandonedByUserId);
        visit.HasIndex(entity => entity.RepresentativeId, "IX_Visits_RepresentativeId_InProgress")
            .IsUnique()
            .HasFilter("\"Status\" = 'InProgress'");
    }
}
