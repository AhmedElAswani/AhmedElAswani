namespace MediTrack.Api.Models;

public class IdempotencyKey
{
    public long Id { get; set; }

    public required string UserId { get; set; }

    public required string Operation { get; set; }

    public required string IdempotencyKeyValue { get; set; }

    public int? ResultEntityId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
}
