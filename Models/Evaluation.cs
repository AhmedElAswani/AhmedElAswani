namespace MediTrack.Api.Models;

public class Evaluation
{
    public int Id { get; set; }

    public int CompanyId { get; set; }

    public int VisitId { get; set; }

    public required string EvaluatorUserId { get; set; }

    public byte Score { get; set; }

    public string? Comment { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
