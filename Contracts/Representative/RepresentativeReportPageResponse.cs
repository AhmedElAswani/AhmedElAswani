namespace MediTrack.Api.Contracts.Representative;

public sealed record RepresentativeReportPageResponse(
    IReadOnlyList<RepresentativeReportResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);
