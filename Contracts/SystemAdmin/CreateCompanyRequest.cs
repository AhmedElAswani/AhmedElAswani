namespace MediTrack.Api.Contracts.SystemAdmin;

public sealed record CreateCompanyRequest(
    string? CompanyName,
    string? TimeZoneId,
    string? AdminEmail,
    string? AdminFullName,
    string? AdminInitialPassword);