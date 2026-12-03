namespace MediTrack.Api.Contracts.Representative;

public sealed record RepresentativePerformanceResponse(
    DateOnly FromDate,
    DateOnly ToDate,
    string TimeZoneId,
    int CompletedVisitCount,
    int AbandonedVisitCount,
    int SubmittedReportVersionCount,
    decimal? AverageEvaluationScore,
    decimal? CompletedVisitRate);
