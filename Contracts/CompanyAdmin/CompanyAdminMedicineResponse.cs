namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record CompanyAdminMedicineResponse(
    int Id,
    string Name,
    string? Strength,
    string? DosageForm,
    string? Description,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
