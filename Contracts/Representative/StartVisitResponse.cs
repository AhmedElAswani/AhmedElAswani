namespace MediTrack.Api.Contracts.Representative;

public sealed record StartVisitResponse(
    int VisitId,
    int TaskId,
    string Status,
    DateTime StartedAtUtc,
    decimal CheckInLatitude,
    decimal CheckInLongitude,
    decimal CheckInAccuracyMeters);
