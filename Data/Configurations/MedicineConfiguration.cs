using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class MedicineConfiguration : IEntityTypeConfiguration<Medicine>
{
    public void Configure(EntityTypeBuilder<Medicine> medicine)
    {
        medicine.ToTable("Medicines");
        medicine.HasKey(entity => entity.Id);
        medicine.Property(entity => entity.CompanyId).IsRequired();
        medicine.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        medicine.Property(entity => entity.Strength).HasMaxLength(100);
        medicine.Property(entity => entity.DosageForm).HasMaxLength(50);
        medicine.Property(entity => entity.Description).HasMaxLength(1000);
        medicine.Property(entity => entity.IsActive).IsRequired();
        medicine.Property(entity => entity.CreatedAtUtc).IsRequired();
        medicine.Property(entity => entity.UpdatedAtUtc).IsRequired();

        medicine.HasOne<Company>()
            .WithMany()
            .HasForeignKey(entity => entity.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        medicine.HasIndex(entity => new
        {
            entity.CompanyId,
            entity.Name
        });

        medicine.HasAlternateKey(entity => new { entity.CompanyId, entity.Id });
    }
}
