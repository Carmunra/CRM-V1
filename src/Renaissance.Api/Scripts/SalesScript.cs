using Renaissance.Api.Data;

namespace Renaissance.Api.Scripts;

public sealed class SalesScript
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerUserId { get; set; }
    public User? OwnerUser { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public string Category { get; set; } = "General";
    public int UsageCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
