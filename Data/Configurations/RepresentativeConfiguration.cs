using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class RepresentativeConfiguration : IEntityTypeConfiguration<Representative>
{
    public void Configure(EntityTypeBuilder<Representative> builder)
    {
        builder.ToTable("Representatives", table =>
            table.HasCheckConstraint(
                "CK_Representatives_Role",
                "\"Role\" = 'Representative'"));

        builder.HasKey(entity => entity.UserId);
        builder.Property(entity => entity.CompanyId).IsRequired();
        builder.Property(entity => entity.Role)
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(entity => entity.EmployeeCode)
            .HasMaxLength(50);
        builder.Property(entity => entity.IsActive).IsRequired();
        builder.Property(entity => entity.CreatedAtUtc).IsRequired();
        builder.Property(entity => entity.UpdatedAtUtc).IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<Representative>(entity => entity.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<Company>()
            .WithMany()
            .HasForeignKey(entity => entity.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(entity => new
            {
                entity.CompanyId,
                entity.EmployeeCode
            })
            .IsUnique()
            .HasFilter("\"EmployeeCode\" IS NOT NULL");
    }
}
