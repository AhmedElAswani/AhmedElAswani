using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediTrack.Api.Data.Configurations;

public sealed class IdempotencyKeyConfiguration : IEntityTypeConfiguration<IdempotencyKey>
{
    public void Configure(EntityTypeBuilder<IdempotencyKey> idempotencyKey)
    {
        idempotencyKey.ToTable("IdempotencyKeys", table =>
        {
            table.HasCheckConstraint(
                "CK_IdempotencyKeys_Operation",
                "\"Operation\" IN ('TaskCreate', 'VisitStart', 'ReportSubmit')");
            table.HasCheckConstraint(
                "CK_IdempotencyKeys_Expiration",
                "\"ExpiresAtUtc\" > \"CreatedAtUtc\"");
        });

        idempotencyKey.HasKey(entity => entity.Id);
        idempotencyKey.Property(entity => entity.UserId)
            .IsRequired();
        idempotencyKey.Property(entity => entity.Operation)
            .HasMaxLength(20)
            .IsRequired();
        idempotencyKey.Property(entity => entity.IdempotencyKeyValue)
            .HasColumnName("IdempotencyKey")
            .HasMaxLength(100)
            .IsRequired();
        idempotencyKey.Property(entity => entity.ResultEntityId);
        idempotencyKey.Property(entity => entity.CreatedAtUtc).IsRequired();
        idempotencyKey.Property(entity => entity.ExpiresAtUtc).IsRequired();

        idempotencyKey.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        idempotencyKey.HasIndex(entity => new
            {
                entity.UserId,
                entity.Operation,
                entity.IdempotencyKeyValue
            })
            .IsUnique();

        idempotencyKey.HasIndex(entity => entity.ExpiresAtUtc);
    }
}
