namespace MediTrack.Api.Models;

public class Visit
{
    public int Id { get; set; }

    public int CompanyId { get; set; }

    public int TaskId { get; set; }

    public required string RepresentativeId { get; set; }

    public int CustomerId { get; set; }

    public decimal CustomerLatitude { get; set; }

    public decimal CustomerLongitude { get; set; }

    public DateTime StartedAtUtc { get; set; }

    public decimal CheckInLatitude { get; set; }

    public decimal CheckInLongitude { get; set; }

    public decimal CheckInAccuracyMeters { get; set; }

    public required string Status { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public DateTime? AbandonedAtUtc { get; set; }

    public string? AbandonedByUserId { get; set; }

    public string? AbandonReason { get; set; }

    public uint Version { get; set; }
}
