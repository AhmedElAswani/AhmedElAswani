namespace MediTrack.Api.Contracts.Representative;

public sealed record SubmitVisitReportRequest(
    string? Summary,
    string? Notes,
    string? NextStep);
