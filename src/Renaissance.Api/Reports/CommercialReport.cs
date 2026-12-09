using Renaissance.Api.Data;

namespace Renaissance.Api.Reports;

public sealed class CommercialReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerUserId { get; set; }
    public User? OwnerUser { get; set; }
    public required string Kind { get; set; }
    public required string Title { get; set; }
    public string? PreparedBy { get; set; }
    public string? Department { get; set; }
    public DateOnly ReportDate { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    public required string Content { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<CommercialReportRevision> Revisions { get; set; } = [];
}

public sealed class CommercialReportRevision
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public Guid OwnerUserId { get; set; }
    public User? OwnerUser { get; set; }
    public DateTimeOffset SavedAt { get; set; } = DateTimeOffset.UtcNow;
    public required string Snapshot { get; set; }
}
