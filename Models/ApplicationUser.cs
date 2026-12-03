using Microsoft.AspNetCore.Identity;

namespace MediTrack.Api.Models;

public class ApplicationUser : IdentityUser
{
    public required string FullName { get; set; }

    public int? CompanyId { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public required string Role { get; set; }
}