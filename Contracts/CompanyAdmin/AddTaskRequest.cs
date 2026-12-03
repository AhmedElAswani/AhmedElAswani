namespace MediTrack.Api.Contracts.CompanyAdmin;

public sealed record AddTaskRequest(
    string? RepresentativeId,
    int? ClientId,
    string? ScheduledDate,
    IReadOnlyList<int>? MedicineIds);
