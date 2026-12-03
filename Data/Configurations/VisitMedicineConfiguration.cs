using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class VisitMedicineConfiguration : IEntityTypeConfiguration<VisitMedicine>
{
    public void Configure(EntityTypeBuilder<VisitMedicine> visitMedicine)
    {
        visitMedicine.ToTable("VisitMedicines");
        visitMedicine.HasKey(entity => new { entity.VisitId, entity.MedicineId });
        visitMedicine.Property(entity => entity.CompanyId).IsRequired();
        visitMedicine.Property(entity => entity.VisitId).IsRequired();
        visitMedicine.Property(entity => entity.MedicineId).IsRequired();
        visitMedicine.Property(entity => entity.MedicineName).HasMaxLength(200).IsRequired();
        visitMedicine.Property(entity => entity.Strength).HasMaxLength(100);
        visitMedicine.Property(entity => entity.DosageForm).HasMaxLength(50);
        visitMedicine.Property(entity => entity.Description).HasMaxLength(1000);

        visitMedicine.HasOne<Visit>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.VisitId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        visitMedicine.HasOne<Medicine>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.MedicineId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        visitMedicine.HasIndex(entity => new { entity.CompanyId, entity.VisitId });
        visitMedicine.HasIndex(entity => new { entity.CompanyId, entity.MedicineId });
    }
}
