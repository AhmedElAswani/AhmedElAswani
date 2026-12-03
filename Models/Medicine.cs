namespace MediTrack.Api.Models;

public class Medicine
{
    public int Id { get; set; }

    public int CompanyId { get; set; }

    public required string Name { get; set; }

    public string? Strength { get; set; }

    public string? DosageForm { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
