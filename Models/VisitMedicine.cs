namespace MediTrack.Api.Models;

public class VisitMedicine
{
    public int CompanyId { get; set; }

    public int VisitId { get; set; }

    public int MedicineId { get; set; }

    public required string MedicineName { get; set; }

    public string? Strength { get; set; }

    public string? DosageForm { get; set; }

    public string? Description { get; set; }
}
