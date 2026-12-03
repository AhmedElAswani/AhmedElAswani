using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class EvaluationConfiguration : IEntityTypeConfiguration<Evaluation>
{
    public void Configure(EntityTypeBuilder<Evaluation> evaluation)
    {
        evaluation.ToTable("Evaluations", table =>
            table.HasCheckConstraint(
                "CK_Evaluations_Score",
                "\"Score\" BETWEEN 1 AND 5"));

        evaluation.HasKey(entity => entity.Id);
        evaluation.Property(entity => entity.CompanyId).IsRequired();
        evaluation.Property(entity => entity.VisitId).IsRequired();
        evaluation.Property(entity => entity.EvaluatorUserId)
            .IsRequired();
        evaluation.Property(entity => entity.Score).IsRequired();
        evaluation.Property(entity => entity.Comment).HasMaxLength(1000);
        evaluation.Property(entity => entity.CreatedAtUtc).IsRequired();

        evaluation.HasOne<Visit>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.VisitId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        evaluation.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entity => entity.EvaluatorUserId)
            .OnDelete(DeleteBehavior.NoAction);

        evaluation.HasIndex(entity => new { entity.CompanyId, entity.VisitId })
            .IsUnique();
    }
}
