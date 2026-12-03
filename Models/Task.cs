namespace MediTrack.Api.Models;

public class Task
{
    public int Id { get; set; }

    public int CompanyId { get; set; }

    public required string RepresentativeId { get; set; }

    public int CustomerId { get; set; }

    public DateOnly ScheduledDate { get; set; }

    public required string Status { get; set; }

    public required string CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public DateTime? CancelledAtUtc { get; set; }

    public string? CancelledByUserId { get; set; }

    public string? CancelReason { get; set; }

    public uint Version { get; set; }
}
