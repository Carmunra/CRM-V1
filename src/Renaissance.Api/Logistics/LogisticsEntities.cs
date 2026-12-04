using Renaissance.Api.Catalog;
using Renaissance.Api.Data;

namespace Renaissance.Api.Logistics;

public enum StockMovementType
{
    Inbound,
    Outbound,
    Adjustment,
    Reservation,
    ReservationRelease,
    SeparationOutbound
}

public enum TransportModal
{
    Air,
    Sea,
    Road,
    Courier
}

public enum LogisticsQuoteStatus
{
    Pending,
    Answered,
    Cancelled
}

public enum LogisticsQuoteTriggerReason
{
    OutOfStock,
    SpecialFreight,
    Both
}

public sealed class WarehouseStockLot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public CatalogProduct? Product { get; set; }
    public required string LotNumber { get; set; }
    public DateOnly? ExpirationDate { get; set; }
    public int PhysicalQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public int Revision { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class StockMovement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LotId { get; set; }
    public WarehouseStockLot? Lot { get; set; }
    public Guid ProductId { get; set; }
    public CatalogProduct? Product { get; set; }
    public StockMovementType MovementType { get; set; }
    public int QuantityDelta { get; set; }
    public int PreviousQuantity { get; set; }
    public int NewQuantity { get; set; }
    public required string Reason { get; set; }
    public string? ExternalReference { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class StandardLeadTime
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string DestinationCountry { get; set; }
    public TransportModal Modal { get; set; }
    public int EstimatedBusinessDays { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class LogisticsQuoteRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProposalId { get; set; }
    public int ProposalRevision { get; set; }
    public Guid OpportunityId { get; set; }
    public Guid ClientId { get; set; }
    public Client? Client { get; set; }
    public Guid RequestedByUserId { get; set; }
    public User? RequestedByUser { get; set; }
    public required string DestinationCountry { get; set; }
    public TransportModal Modal { get; set; }
    public LogisticsQuoteTriggerReason TriggerReason { get; set; }
    public string? SellerNotes { get; set; }
    public required string ItemsSnapshotJson { get; set; }
    public LogisticsQuoteStatus Status { get; set; } = LogisticsQuoteStatus.Pending;
    public int? EstimatedLeadTimeDays { get; set; }
    public decimal? EstimatedFreightUsd { get; set; }
    public string? LogisticsNotes { get; set; }
    public Guid? AnsweredByUserId { get; set; }
    public User? AnsweredByUser { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
