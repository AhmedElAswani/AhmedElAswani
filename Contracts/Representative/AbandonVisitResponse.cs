namespace MediTrack.Api.Contracts.Representative;

public sealed record AbandonVisitResponse(
    int VisitId,
    string Status,
    DateTime AbandonedAtUtc,
    string AbandonReason);
