using Renaissance.Api.Data;

namespace Renaissance.Api.Tasks;

public sealed class SellerSettings
{
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public string? DisplayName { get; set; }
    public string? Department { get; set; }
    public int DailyNewContactsTarget { get; set; } = 10;
    public int FollowUpHorizonDays { get; set; } = 7;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
