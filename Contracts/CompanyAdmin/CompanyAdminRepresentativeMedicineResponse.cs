namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record CompanyAdminRepresentativeMedicineResponse(
    int MedicineId,
    string Name,
    string? Strength,
    string? DosageForm,
    string? Description,
    bool IsActive,
    DateTime AssignedAtUtc);
