namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record CompanyAdminClientResponse(
    int Id,
    string Name,
    string? Address,
    string? Phone,
    decimal Latitude,
    decimal Longitude,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
