namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record PendingReportCustomer(
    int Id,
    string Name,
    string? Address);
