namespace MediTrack.Api.Models;

public class Company
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public required string TimeZoneId { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
