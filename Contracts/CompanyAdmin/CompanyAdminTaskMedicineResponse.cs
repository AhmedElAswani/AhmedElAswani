namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record CompanyAdminTaskMedicineResponse(
    int MedicineId,
    string Name,
    string? Strength,
    string? DosageForm,
    string? Description,
    bool IsActive);
