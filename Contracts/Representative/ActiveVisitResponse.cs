namespace MediTrack.Api.Contracts.Representative;

public sealed record ActiveVisitResponse(
    int VisitId,
    int TaskId,
    string Status,
    DateTime StartedAtUtc,
    DateOnly ScheduledDate,
    decimal CheckInLatitude,
    decimal CheckInLongitude,
    decimal CheckInAccuracyMeters,
    ActiveVisitCustomer Customer,
    IReadOnlyList<ActiveVisitMedicine> Medicines);

public sealed record ActiveVisitCustomer(
    int Id,
    string Name,
    string? Address,
    string? Phone,
    decimal Latitude,
    decimal Longitude);

public sealed record ActiveVisitMedicine(
    int MedicineId,
    string Name,
    string? Strength,
    string? DosageForm,
    string? Description);
