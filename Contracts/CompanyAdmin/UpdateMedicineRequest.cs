namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record UpdateMedicineRequest(
    string? Name,
    string? Strength,
    string? DosageForm,
    string? Description);
