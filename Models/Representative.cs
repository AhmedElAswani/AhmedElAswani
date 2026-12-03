namespace MediTrack.Api.Models;

public class Representative
{
    public required string UserId { get; set; }

    public int CompanyId { get; set; }

    public required string Role { get; set; }

    public string? EmployeeCode { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
