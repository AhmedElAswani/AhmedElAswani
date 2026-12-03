namespace MediTrack.Api.Contracts.Representative;

public sealed record StartVisitRequest(
    decimal? Latitude,
    decimal? Longitude,
    decimal? AccuracyMeters);
