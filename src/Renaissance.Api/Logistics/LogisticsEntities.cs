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

public enum LogisticsOrderStatus
{
    AwaitingSeparation,
    InSeparation,
    Shipped,
    DeliveryIssue,
    Delivered
}

public enum LogisticsIncidentType
{
    CustomsHold,
    ShipmentDelay,
    Documentation,
    DamageOrLoss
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

public sealed class LogisticsOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesOrderId { get; set; }
    public SalesOrder? SalesOrder { get; set; }
    public required string OrderNumber { get; set; }
    public Guid ClientId { get; set; }
    public Client? Client { get; set; }
    public LogisticsOrderStatus Status { get; set; } = LogisticsOrderStatus.AwaitingSeparation;
    public string? DestinationCountry { get; set; }
    public string? ShippingAddress { get; set; }
    public required string ItemsSnapshotJson { get; set; }
    public string? CarrierName { get; set; }
    public string? TrackingCode { get; set; }
    public TransportModal? Modal { get; set; }
    public DateTimeOffset? SeparationStartedAt { get; set; }
    public Guid? SeparationStartedByUserId { get; set; }
    public DateTimeOffset? ShippedAt { get; set; }
    public DateOnly? EstimatedDeliveryDate { get; set; }
    public Guid? ShippedByUserId { get; set; }
    public DateOnly? DeliveredDate { get; set; }
    public string? PodReference { get; set; }
    public Guid? DeliveredByUserId { get; set; }
    public int Revision { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<LogisticsOrderReservation> Reservations { get; } = [];
    public List<LogisticsIncident> Incidents { get; } = [];
}

public sealed class LogisticsOrderReservation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LogisticsOrderId { get; set; }
    public Guid ProductId { get; set; }
    public CatalogProduct? Product { get; set; }
    public Guid LotId { get; set; }
    public WarehouseStockLot? Lot { get; set; }
    public int Quantity { get; set; }
    public bool IsDeducted { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeductedAt { get; set; }
}

public sealed class LogisticsIncident
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LogisticsOrderId { get; set; }
    public LogisticsIncidentType Type { get; set; }
    public required string Description { get; set; }
    public required string ActionPlan { get; set; }
    public bool IsResolved { get; set; }
    public string? ResolutionNotes { get; set; }
    public Guid? ResolvedByUserId { get; set; }
    public User? ResolvedByUser { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public Guid CreatedByUserId { get; set; }
    public User? CreatedByUser { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
