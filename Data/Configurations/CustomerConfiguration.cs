using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> customer)
    {
        customer.ToTable("Customers");
        customer.HasKey(entity => entity.Id);
        customer.Property(entity => entity.CompanyId).IsRequired();
        customer.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        customer.Property(entity => entity.Address).HasMaxLength(300);
        customer.Property(entity => entity.Phone).HasMaxLength(30);
        customer.Property(entity => entity.Latitude).HasPrecision(9, 6).IsRequired();
        customer.Property(entity => entity.Longitude).HasPrecision(9, 6).IsRequired();
        customer.Property(entity => entity.IsActive).IsRequired();
        customer.Property(entity => entity.CreatedAtUtc).IsRequired();
        customer.Property(entity => entity.UpdatedAtUtc).IsRequired();

        customer.HasOne<Company>()
            .WithMany()
            .HasForeignKey(entity => entity.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        customer.HasAlternateKey(entity => new { entity.CompanyId, entity.Id });
    }
}
