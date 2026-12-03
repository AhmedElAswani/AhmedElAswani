using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class RepresentativeMedicineConfiguration : IEntityTypeConfiguration<RepresentativeMedicine>
{
    public void Configure(EntityTypeBuilder<RepresentativeMedicine> representativeMedicine)
    {
        representativeMedicine.ToTable("RepresentativeMedicines");
        representativeMedicine.HasKey(entity => entity.Id);
        representativeMedicine.Property(entity => entity.CompanyId).IsRequired();
        representativeMedicine.Property(entity => entity.RepresentativeId)
            .IsRequired();
        representativeMedicine.Property(entity => entity.MedicineId).IsRequired();
        representativeMedicine.Property(entity => entity.AssignedAtUtc).IsRequired();

        representativeMedicine.HasOne<Company>()
            .WithMany()
            .HasForeignKey(entity => entity.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        representativeMedicine.HasOne<Representative>()
            .WithMany()
            .HasForeignKey(entity => entity.RepresentativeId)
            .OnDelete(DeleteBehavior.NoAction);

        representativeMedicine.HasOne<Medicine>()
            .WithMany()
            .HasForeignKey(entity => entity.MedicineId)
            .OnDelete(DeleteBehavior.NoAction);

        representativeMedicine.HasIndex(entity => new
            {
                entity.RepresentativeId,
                entity.MedicineId
            })
            .IsUnique();

        representativeMedicine.HasIndex(entity => entity.MedicineId);
    }
}
