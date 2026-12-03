namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record ApproveVisitReportRequest(
    int Score,
    string? Comment);
