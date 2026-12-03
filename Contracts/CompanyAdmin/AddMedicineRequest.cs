namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record AddMedicineRequest(
    string? Name,
    string? Strength,
    string? DosageForm,
    string? Description);
