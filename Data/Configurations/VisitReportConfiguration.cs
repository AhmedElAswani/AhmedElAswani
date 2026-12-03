using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class VisitReportConfiguration : IEntityTypeConfiguration<VisitReport>
{
    public void Configure(EntityTypeBuilder<VisitReport> visitReport)
    {
        visitReport.ToTable("VisitReports", table =>
        {
            table.HasCheckConstraint(
                "CK_VisitReports_Status",
                "\"Status\" IN ('PendingReview', 'Approved', 'RevisionRequested')");
            table.HasCheckConstraint(
                "CK_VisitReports_VersionNumber",
                "\"VersionNumber\" > 0");
            table.HasCheckConstraint(
                "CK_VisitReports_Summary",
                "length(trim(\"Summary\")) > 0");
            table.HasCheckConstraint(
                "CK_VisitReports_ReviewMetadata",
                "(\"Status\" = 'PendingReview' AND \"ReviewedByUserId\" IS NULL AND \"ReviewedAtUtc\" IS NULL AND \"ReviewComment\" IS NULL) OR (\"Status\" IN ('Approved', 'RevisionRequested') AND \"ReviewedByUserId\" IS NOT NULL AND \"ReviewedAtUtc\" IS NOT NULL)");
        });

        visitReport.HasKey(entity => entity.Id);
        visitReport.Property(entity => entity.CompanyId).IsRequired();
        visitReport.Property(entity => entity.VisitId).IsRequired();
        visitReport.Property(entity => entity.VersionNumber).IsRequired();
        visitReport.Property(entity => entity.Summary).HasMaxLength(2000).IsRequired();
        visitReport.Property(entity => entity.Notes).HasMaxLength(4000);
        visitReport.Property(entity => entity.NextStep).HasMaxLength(1000);
        visitReport.Property(entity => entity.SubmittedByUserId).IsRequired();
        visitReport.Property(entity => entity.SubmittedAtUtc).IsRequired();
        visitReport.Property(entity => entity.Status).HasMaxLength(20).IsRequired();
        visitReport.Property(entity => entity.ReviewedByUserId);
        visitReport.Property(entity => entity.ReviewedAtUtc);
        visitReport.Property(entity => entity.ReviewComment).HasMaxLength(1000);
        visitReport.Property(entity => entity.Version).IsRowVersion();

        visitReport.HasOne<Visit>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.VisitId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        visitReport.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entity => entity.SubmittedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        visitReport.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entity => entity.ReviewedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        visitReport.HasIndex(entity => new
            {
                entity.CompanyId,
                entity.VisitId,
                entity.VersionNumber
            })
            .IsUnique();

        visitReport.HasIndex(
                entity => new { entity.CompanyId, entity.VisitId },
                "IX_VisitReports_CompanyId_VisitId_PendingReview")
            .IsUnique()
            .HasFilter("\"Status\" = 'PendingReview'");

        visitReport.HasIndex(
                entity => new { entity.CompanyId, entity.VisitId },
                "IX_VisitReports_CompanyId_VisitId_Approved")
            .IsUnique()
            .HasFilter("\"Status\" = 'Approved'");
    }
}
