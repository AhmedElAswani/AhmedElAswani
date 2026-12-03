namespace MediTrack.Api.Models;

public class AuditLog
{
    public long Id { get; set; }

    public int? CompanyId { get; set; }

    public required string ActorUserId { get; set; }

    public required string Action { get; set; }

    public required string EntityType { get; set; }

    public required string EntityId { get; set; }

    public string? Details { get; set; }

    public DateTime OccurredAtUtc { get; set; }
}
