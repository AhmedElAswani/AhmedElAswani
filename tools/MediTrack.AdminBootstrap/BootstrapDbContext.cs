#if MEDI_TRACK_ADMIN_BOOTSTRAP
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MediTrack.AdminBootstrap;

public sealed class BootstrapDbContext : IdentityUserContext<ApplicationUser>
{
    public BootstrapDbContext(DbContextOptions<BootstrapDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        var user = builder.Entity<ApplicationUser>();
        user.Ignore(applicationUser => applicationUser.FullName);
        user.Ignore(applicationUser => applicationUser.CompanyId);
        user.Ignore(applicationUser => applicationUser.IsActive);
        user.Ignore(applicationUser => applicationUser.CreatedAtUtc);
        user.Ignore(applicationUser => applicationUser.UpdatedAtUtc);
    }
}
#endif
