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
