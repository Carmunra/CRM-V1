using Renaissance.Api.Data;

namespace Renaissance.Api.Proposals;

public enum ProposalApprovalStatus
{
    NotRequired,
    Pending,
    Approved,
    Rejected
}

public sealed class Proposal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpportunityId { get; set; }
    public Guid ResponsibleUserId { get; set; }
    public string Currency { get; set; } = "USD";
    public int Revision { get; set; } = 1;
    public bool PendingApproval { get; set; }
    public ProposalApprovalStatus ApprovalStatus { get; set; } = ProposalApprovalStatus.NotRequired;
    public Guid? ApprovalDecidedByUserId { get; set; }
    public DateTimeOffset? ApprovalDecidedAt { get; set; }
    public string? ApprovalNotes { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FreightAmount { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public string? CommercialTerms { get; set; }
    public string Language { get; set; } = "PT";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<ProposalItem> Items { get; } = [];
}

public sealed class ProposalItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProposalId { get; set; }
    public Guid? CatalogProductId { get; set; }
    public required string Description { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal? EvaluatedMinimumPrice { get; set; }
    public int Position { get; set; }
}

public sealed class ProposalVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProposalId { get; set; }
    public int VersionNumber { get; set; }
    public required string PublicCode { get; set; }
    public int DraftRevision { get; set; }
    public string? IdempotencyKey { get; set; }
    public string Currency { get; set; } = "USD";
    public string Language { get; set; } = "PT";
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FreightAmount { get; set; }
    public decimal Total { get; set; }
    public required string SnapshotJson { get; set; }
    public Guid IssuedByUserId { get; set; }
    public DateTimeOffset IssuedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum ProposalCommercialOutcome
{
    Pending,
    Accepted,
    Rejected
}

public sealed class ProposalTrackingEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProposalVersionId { get; set; }
    public Guid OpportunityId { get; set; }
    public required string EventType { get; set; }
    public OpportunityContactChannel? Channel { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public ProposalCommercialOutcome? Outcome { get; set; }
    public string? Notes { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}
