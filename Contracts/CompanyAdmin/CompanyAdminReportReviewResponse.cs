namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record CompanyAdminReportReviewResponse(
    int ReportId,
    int VisitId,
    int VersionNumber,
    string Status,
    DateTime ReviewedAtUtc,
    string? ReviewComment,
    int? EvaluationId,
    byte? EvaluationScore,
    string? EvaluationComment);
