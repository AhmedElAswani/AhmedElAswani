namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record UpdateRepresentativeRequest(
    string? FullName,
    string? PhoneNumber,
    string? EmployeeCode);
