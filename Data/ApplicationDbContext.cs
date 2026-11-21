using MediTrack.Api;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MediTrack.Api.Data;

public class ApplicationDbContext : IdentityUserContext<ApplicationUser>
{
    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Representative> Representatives => Set<Representative>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        var user = builder.Entity<ApplicationUser>();

        user.Property(applicationUser => applicationUser.FullName)
            .HasMaxLength(150)
            .IsRequired();

        user.Property(applicationUser => applicationUser.Role)
            .HasMaxLength(20)
            .IsRequired();

        user.Property(applicationUser => applicationUser.IsActive)
            .IsRequired();

        user.Property(applicationUser => applicationUser.CreatedAtUtc)
            .IsRequired();

        user.Property(applicationUser => applicationUser.UpdatedAtUtc)
            .IsRequired();

        user.HasOne<Company>()
            .WithMany()
            .HasForeignKey(applicationUser => applicationUser.CompanyId)
            .OnDelete(DeleteBehavior.NoAction);

        user.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_AspNetUsers_Role_AllowedValues",
                "[Role] IN (N'SystemAdmin', N'CompanyAdmin', N'Representative')");
            table.HasCheckConstraint(
                "CK_AspNetUsers_Role_CompanyId",
                "([Role] = N'SystemAdmin' AND [CompanyId] IS NULL) OR ([Role] IN (N'CompanyAdmin', N'Representative') AND [CompanyId] IS NOT NULL)");
        });

        user.HasIndex(applicationUser => applicationUser.Role)
            .IsUnique()
            .HasDatabaseName("IX_AspNetUsers_SystemAdminRole")
            .HasFilter("[Role] = N'SystemAdmin'");

        user.HasIndex(applicationUser => new
            {
                applicationUser.CompanyId,
                applicationUser.Role,
                applicationUser.IsActive
            });

        builder.Entity<Company>(company =>
        {
            company.ToTable("Companies");
            company.HasKey(entity => entity.Id);
            company.Property(entity => entity.Id).UseIdentityColumn();
            company.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
            company.Property(entity => entity.TimeZoneId).HasMaxLength(64).IsRequired();
            company.Property(entity => entity.IsActive).IsRequired();
            company.Property(entity => entity.CreatedAtUtc).IsRequired();
            company.Property(entity => entity.UpdatedAtUtc).IsRequired();
        });

        builder.Entity<Representative>(representative =>
        {
            representative.ToTable("Representatives", table =>
                table.HasCheckConstraint(
                    "CK_Representatives_Role",
                    "[Role] = N'Representative'"));

            representative.HasKey(entity => entity.UserId);
            representative.Property(entity => entity.UserId)
                .HasColumnType("nvarchar(450)");
            representative.Property(entity => entity.CompanyId).IsRequired();
            representative.Property(entity => entity.Role)
                .HasMaxLength(20)
                .IsRequired();
            representative.Property(entity => entity.EmployeeCode)
                .HasMaxLength(50);
            representative.Property(entity => entity.IsActive).IsRequired();
            representative.Property(entity => entity.CreatedAtUtc).IsRequired();
            representative.Property(entity => entity.UpdatedAtUtc).IsRequired();

            representative.HasOne<ApplicationUser>()
                .WithOne()
                .HasForeignKey<Representative>(entity => entity.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            representative.HasOne<Company>()
                .WithMany()
                .HasForeignKey(entity => entity.CompanyId)
                .OnDelete(DeleteBehavior.NoAction);

            representative.HasIndex(entity => new
                {
                    entity.CompanyId,
                    entity.EmployeeCode
                })
                .IsUnique()
                .HasFilter("[EmployeeCode] IS NOT NULL");
        });

        builder.Entity<AuditLog>(auditLog =>
        {
            auditLog.ToTable("AuditLogs");
            auditLog.HasKey(entity => entity.Id);
            auditLog.Property(entity => entity.Id).UseIdentityColumn();
            auditLog.Property(entity => entity.CompanyId);
            auditLog.Property(entity => entity.ActorUserId)
                .HasColumnType("nvarchar(450)")
                .IsRequired();
            auditLog.Property(entity => entity.Action).HasMaxLength(50).IsRequired();
            auditLog.Property(entity => entity.EntityType).HasMaxLength(50).IsRequired();
            auditLog.Property(entity => entity.EntityId).HasMaxLength(64).IsRequired();
            auditLog.Property(entity => entity.Details).HasMaxLength(2000);
            auditLog.Property(entity => entity.OccurredAtUtc).IsRequired();

            auditLog.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(entity => entity.ActorUserId)
                .OnDelete(DeleteBehavior.NoAction);

            auditLog.HasOne<Company>()
                .WithMany()
                .HasForeignKey(entity => entity.CompanyId)
                .OnDelete(DeleteBehavior.NoAction);

            auditLog.HasIndex(entity => new
                {
                    entity.CompanyId,
                    entity.OccurredAtUtc
                })
                .IsDescending(false, true);

            auditLog.HasIndex(entity => new
            {
                entity.EntityType,
                entity.EntityId
            });
        });

        user
            .HasIndex(user => user.NormalizedEmail)
            .IsUnique()
            .HasDatabaseName("EmailIndex")
            .HasFilter("[NormalizedEmail] IS NOT NULL");
    }
}