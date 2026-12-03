namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record UpdateTaskRequest(
    string? RepresentativeId,
    int? ClientId,
    string? ScheduledDate,
    IReadOnlyList<int>? MedicineIds);
