namespace MediTrack.Api.Contracts.Representative;

public sealed record SubmitVisitReportResponse(
    int ReportId,
    int VisitId,
    int VersionNumber,
    string Summary,
    string? Notes,
    string? NextStep,
    string Status,
    DateTime SubmittedAtUtc);
