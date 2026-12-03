namespace MediTrack.Api.Contracts.SystemAdmin;

public sealed record CreateCompanyResponse(
    int CompanyId,
    string CompanyName,
    string TimeZoneId,
    string AdminUserId,
    string AdminEmail,
    string AdminFullName);