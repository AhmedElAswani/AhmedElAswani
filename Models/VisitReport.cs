namespace MediTrack.Api.Models;

public class VisitReport
{
    public int Id { get; set; }

    public int CompanyId { get; set; }

    public int VisitId { get; set; }

    public int VersionNumber { get; set; }

    public required string Summary { get; set; }

    public string? Notes { get; set; }

    public string? NextStep { get; set; }

    public required string SubmittedByUserId { get; set; }

    public DateTime SubmittedAtUtc { get; set; }

    public required string Status { get; set; }

    public string? ReviewedByUserId { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    public string? ReviewComment { get; set; }

    public uint Version { get; set; }
}
