namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record PendingReportItem(
    int ReportId,
    int VersionNumber,
    string Status,
    DateTime SubmittedAtUtc,
    int VisitId,
    DateOnly? ScheduledDate,
    string Summary,
    string? Notes,
    string? NextStep,
    PendingReportCustomer Customer,
    PendingReportRepresentative Representative);
