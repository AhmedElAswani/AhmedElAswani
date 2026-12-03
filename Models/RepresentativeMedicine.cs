namespace MediTrack.Api.Models;

public class RepresentativeMedicine
{
    public int Id { get; set; }

    public int CompanyId { get; set; }

    public required string RepresentativeId { get; set; }

    public int MedicineId { get; set; }

    public DateTime AssignedAtUtc { get; set; }
}
