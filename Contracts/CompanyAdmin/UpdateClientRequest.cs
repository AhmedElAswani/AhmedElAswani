namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record UpdateClientRequest(
    string? Name,
    string? Address,
    string? Phone);
