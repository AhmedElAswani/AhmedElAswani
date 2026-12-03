namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record UpdateClientLocationRequest(
    decimal? Latitude,
    decimal? Longitude);
