namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record AddClientRequest(
    string? Name,
    string? Address,
    string? Phone,
    decimal? Latitude,
    decimal? Longitude);
