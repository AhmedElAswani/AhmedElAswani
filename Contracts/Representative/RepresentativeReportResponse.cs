namespace MediTrack.Api.Contracts.Representative;

public sealed record RepresentativeReportResponse(
    int ReportId,
    int VisitId,
    int VersionNumber,
    string Summary,
    string? Notes,
    string? NextStep,
    string Status,
    DateTime SubmittedAtUtc,
    DateTime? ReviewedAtUtc,
    string? ReviewComment,
    string CustomerName,
    DateTime VisitStartedAtUtc,
    DateTime? VisitCompletedAtUtc);
