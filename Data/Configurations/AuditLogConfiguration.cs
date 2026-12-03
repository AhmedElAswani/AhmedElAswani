using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.CompanyId);
        builder.Property(entity => entity.ActorUserId)
            .IsRequired();
        builder.Property(entity => entity.Action).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.EntityType).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.EntityId).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.Details).HasMaxLength(2000);
        builder.Property(entity => entity.OccurredAtUtc).IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entity => entity.ActorUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<Company>()
            .WithMany()
            .HasForeignKey(entity => entity.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(entity => new
            {
                entity.CompanyId,
                entity.OccurredAtUtc
            })
            .IsDescending(false, true);

        builder.HasIndex(entity => new
        {
            entity.EntityType,
            entity.EntityId
        });
    }
}
