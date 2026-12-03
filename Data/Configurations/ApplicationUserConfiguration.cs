using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(applicationUser => applicationUser.FullName)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(applicationUser => applicationUser.Role)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(applicationUser => applicationUser.IsActive)
            .IsRequired();

        builder.Property(applicationUser => applicationUser.CreatedAtUtc)
            .IsRequired();

        builder.Property(applicationUser => applicationUser.UpdatedAtUtc)
            .IsRequired();

        builder.HasOne<Company>()
            .WithMany()
            .HasForeignKey(applicationUser => applicationUser.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_AspNetUsers_Role_AllowedValues",
                "\"Role\" IN ('SystemAdmin', 'CompanyAdmin', 'Representative')");
            table.HasCheckConstraint(
                "CK_AspNetUsers_Role_CompanyId",
                "(\"Role\" = 'SystemAdmin' AND \"CompanyId\" IS NULL) OR (\"Role\" IN ('CompanyAdmin', 'Representative') AND \"CompanyId\" IS NOT NULL)");
        });

        builder.HasIndex(applicationUser => applicationUser.Role)
            .IsUnique()
            .HasDatabaseName("IX_AspNetUsers_SystemAdminRole")
            .HasFilter("\"Role\" = 'SystemAdmin'");

        builder.HasIndex(applicationUser => new
            {
                applicationUser.CompanyId,
                applicationUser.Role,
                applicationUser.IsActive
            });

        builder
            .HasIndex(applicationUser => applicationUser.NormalizedEmail)
            .IsUnique()
            .HasDatabaseName("EmailIndex")
            .HasFilter("\"NormalizedEmail\" IS NOT NULL");
    }
}
