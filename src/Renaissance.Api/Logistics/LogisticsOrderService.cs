using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;
using Renaissance.Api.Proposals;

namespace Renaissance.Api.Logistics;

public sealed record ConfirmOrderPaymentRequest(
    string? PaymentReference,
    decimal? AmountReceived = null,
    DateTimeOffset? PaymentDate = null);

public sealed record ShipLogisticsOrderRequest(
    string? CarrierName,
    string? TrackingCode,
    string? Modal = null,
    DateOnly? EstimatedDeliveryDate = null);

public sealed record DeliverLogisticsOrderRequest(
    DateOnly? DeliveredDate,
    string? PodReference);

public sealed record CreateLogisticsIncidentRequest(
    string? Type,
    string? Description,
    string? ActionPlan);

public sealed record ResolveLogisticsIncidentRequest(string? ResolutionNotes);

public sealed record LogisticsOrderItemSnapshot(
    Guid? CatalogProductId,
    string Description,
    string? Sku,
    int Quantity,
    int? EstimatedBoxes,
    decimal? TotalVolumeM3,
    decimal? TotalGrossWeightKg);

public sealed record LogisticsOrderReservationView(
    Guid Id,
    Guid ProductId,
    string ProductName,
    Guid LotId,
    string LotNumber,
    DateOnly? ExpirationDate,
    int Quantity,
    bool IsDeducted,
    DateTimeOffset? DeductedAt);

public sealed record LogisticsIncidentView(
    Guid Id,
    Guid LogisticsOrderId,
    string Type,
    string Description,
    string ActionPlan,
    bool IsResolved,
    string? ResolutionNotes,
    Guid? ResolvedByUserId,
    string? ResolvedByName,
    DateTimeOffset? ResolvedAt,
    Guid CreatedByUserId,
    string CreatedByName,
    DateTimeOffset CreatedAt);

public sealed record FinanceOrderView(
    Guid Id,
    string OrderNumber,
    Guid ClientId,
    string ClientName,
    string? Country,
    string ResponsibleUserName,
    decimal Total,
    string Currency,
    string PaymentStatus,
    DateTimeOffset? PaymentConfirmedAt,
    string? PaymentReference,
    decimal? PaymentAmountReceived,
    Guid? LogisticsOrderId,
    string? LogisticsStatus,
    DateTimeOffset CreatedAt);

public sealed record LogisticsOrderView(
    Guid Id,
    Guid SalesOrderId,
    string OrderNumber,
    Guid ClientId,
    string ClientName,
    string Status,
    string? DestinationCountry,
    string? ShippingAddress,
    string? CarrierName,
    string? TrackingCode,
    string? Modal,
    DateTimeOffset? SeparationStartedAt,
    DateTimeOffset? ShippedAt,
    DateOnly? EstimatedDeliveryDate,
    DateOnly? DeliveredDate,
    string? PodReference,
    int Revision,
    int OpenIncidentsCount,
    int TotalEstimatedBoxes,
    decimal TotalVolumeM3,
    decimal TotalGrossWeightKg,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<LogisticsOrderItemSnapshot> Items,
    IReadOnlyList<LogisticsOrderReservationView> Reservations,
    IReadOnlyList<LogisticsIncidentView> Incidents);

public sealed record LogisticsAlertsSummaryView(
    int ActiveCount,
    IReadOnlyList<LogisticsOrderView> Orders);

public sealed class LogisticsOrderService(CrmDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<FinanceOrderView>> ListFinanceOrdersAsync(
        string? paymentStatus,
        CancellationToken cancellationToken)
    {
        var query = db.SalesOrders.AsNoTracking()
            .Include(o => o.Client)
            .Include(o => o.ResponsibleUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(paymentStatus))
        {
            if (!Enum.TryParse<SalesOrderPaymentStatus>(paymentStatus.Trim(), ignoreCase: true, out var parsed))
                throw new LogisticsValidationException("Status de pagamento inválido. Use Pending ou Confirmed.");
            query = query.Where(o => o.PaymentStatus == parsed);
        }

        var orders = await query
            .OrderByDescending(o => o.PaymentStatus == SalesOrderPaymentStatus.Pending)
            .ThenByDescending(o => o.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var orderIds = orders.Select(o => o.Id).ToArray();
        var logMap = orderIds.Length == 0
            ? new Dictionary<Guid, (Guid Id, LogisticsOrderStatus Status)>()
            : (await db.LogisticsOrders.AsNoTracking()
                .Where(l => orderIds.Contains(l.SalesOrderId))
                .Select(l => new { l.SalesOrderId, l.Id, l.Status })
                .ToListAsync(cancellationToken))
              .ToDictionary(x => x.SalesOrderId, x => (x.Id, x.Status));

        return orders.Select(o =>
        {
            var hasLog = logMap.TryGetValue(o.Id, out var logInfo);
            return new FinanceOrderView(
                o.Id,
                o.OrderNumber,
                o.ClientId,
                o.Client?.CompanyName ?? string.Empty,
                o.Client?.Country,
                o.ResponsibleUser?.Name ?? string.Empty,
                o.Total,
                o.Currency,
                o.PaymentStatus.ToString(),
                o.PaymentConfirmedAt,
                o.PaymentReference,
                o.PaymentAmountReceived,
                hasLog ? logInfo.Id : null,
                hasLog ? logInfo.Status.ToString() : null,
                o.CreatedAt);
        }).ToArray();
    }

    public async Task<LogisticsOrderView?> ConfirmPaymentAndReleaseAsync(
        Guid salesOrderId,
        Guid actorId,
        ConfirmOrderPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var paymentReference = string.IsNullOrWhiteSpace(request.PaymentReference) ? null : request.PaymentReference.Trim();
        if (paymentReference is null || paymentReference.Length > 200)
            throw new LogisticsValidationException("Informe a referência bancária / SWIFT do pagamento (até 200 caracteres).");

        var order = await db.SalesOrders
            .Include(o => o.Client)
            .SingleOrDefaultAsync(o => o.Id == salesOrderId, cancellationToken);
        if (order is null) return null;

        if (order.PaymentStatus == SalesOrderPaymentStatus.Confirmed ||
            await db.LogisticsOrders.AsNoTracking().AnyAsync(l => l.SalesOrderId == salesOrderId, cancellationToken))
        {
            throw new LogisticsConflictException("O pagamento deste pedido já foi confirmado e liberado para a Logística.");
        }

        var amountReceived = request.AmountReceived ?? order.Total;
        if (amountReceived <= 0 || amountReceived != decimal.Round(amountReceived, 2))
            throw new LogisticsValidationException("Informe um valor recebido positivo com até duas casas decimais.");

        var version = await db.ProposalVersions.AsNoTracking()
            .SingleAsync(v => v.Id == order.ProposalVersionId, cancellationToken);
        var snapshot = JsonSerializer.Deserialize<ProposalVersionSnapshot>(version.SnapshotJson, JsonOptions)
            ?? throw new LogisticsValidationException("Snapshot da proposta vinculada ao pedido está inválido.");

        var catalogIds = snapshot.Items
            .Where(i => i.CatalogProductId is not null)
            .Select(i => i.CatalogProductId!.Value)
            .Distinct()
            .ToArray();

        var products = catalogIds.Length == 0
            ? new Dictionary<Guid, Catalog.CatalogProduct>()
            : await db.CatalogProducts.AsNoTracking()
                .Where(p => catalogIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, cancellationToken);

        var trackedLots = catalogIds.Length == 0
            ? new List<WarehouseStockLot>()
            : await db.WarehouseStockLots
                .Where(l => catalogIds.Contains(l.ProductId))
                .ToListAsync(cancellationToken);

        var lotsByProduct = trackedLots
            .GroupBy(l => l.ProductId)
            .ToDictionary(
                g => g.Key,
                g => g
                    .OrderBy(l => l.ExpirationDate is null ? 1 : 0)
                    .ThenBy(l => l.ExpirationDate)
                    .ThenBy(l => l.LotNumber, StringComparer.Ordinal)
                    .ToList());

        var now = DateTimeOffset.UtcNow;
        var itemSnapshots = new List<LogisticsOrderItemSnapshot>(snapshot.Items.Count);
        var plannedReservations = new List<(WarehouseStockLot Lot, Guid ProductId, int Qty)>();
        var shortages = new List<string>();

        foreach (var item in snapshot.Items)
        {
            Catalog.CatalogProduct? product = null;
            if (item.CatalogProductId is { } prodId)
            {
                products.TryGetValue(prodId, out product);
                var candidateLots = lotsByProduct.GetValueOrDefault(prodId, []);
                var remaining = item.Quantity;

                foreach (var lot in candidateLots)
                {
                    var available = lot.PhysicalQuantity - lot.ReservedQuantity;
                    if (available <= 0) continue;
                    var take = Math.Min(remaining, available);
                    lot.ReservedQuantity += take;
                    lot.Revision++;
                    lot.UpdatedAt = now;
                    plannedReservations.Add((lot, prodId, take));
                    remaining -= take;
                    if (remaining == 0) break;
                }

                if (remaining > 0)
                {
                    shortages.Add($"{product?.Name ?? item.Description} (faltam {remaining} un)");
                }
            }

            int? boxes = null;
            decimal? vol = null;
            decimal? weight = null;
            if (product is not null &&
                product.UnitsPerBox is > 0 &&
                product.BoxLengthCm is > 0 &&
                product.BoxWidthCm is > 0 &&
                product.BoxHeightCm is > 0 &&
                product.BoxGrossWeightKg is > 0)
            {
                var est = CubageCalculator.Calculate(
                    item.Quantity,
                    product.UnitsPerBox,
                    product.BoxLengthCm,
                    product.BoxWidthCm,
                    product.BoxHeightCm,
                    product.BoxGrossWeightKg);
                boxes = est.EstimatedBoxes;
                vol = est.TotalVolumeM3;
                weight = est.TotalGrossWeightKg;
            }

            itemSnapshots.Add(new LogisticsOrderItemSnapshot(
                item.CatalogProductId,
                product?.Name ?? item.Description,
                product?.Sku,
                item.Quantity,
                boxes,
                vol,
                weight));
        }

        if (shortages.Count > 0)
        {
            // Abort atomically without calling SaveChangesAsync so no lot reservation or payment is persisted.
            throw new LogisticsValidationException(
                $"Estoque disponível insuficiente para liberar o pedido {order.OrderNumber}: {string.Join("; ", shortages)}.");
        }

        order.PaymentStatus = SalesOrderPaymentStatus.Confirmed;
        order.PaymentConfirmedAt = request.PaymentDate ?? now;
        order.PaymentConfirmedByUserId = actorId;
        order.PaymentReference = paymentReference;
        order.PaymentAmountReceived = amountReceived;

        var logisticsOrder = new LogisticsOrder
        {
            SalesOrderId = order.Id,
            OrderNumber = order.OrderNumber,
            ClientId = order.ClientId,
            Status = LogisticsOrderStatus.AwaitingSeparation,
            DestinationCountry = snapshot.Opportunity.DestinationCountry ?? order.Client?.Country,
            ShippingAddress = snapshot.Client.ShippingAddress ?? order.Client?.ShippingAddress,
            ItemsSnapshotJson = JsonSerializer.Serialize(itemSnapshots, JsonOptions),
            CreatedAt = now,
            UpdatedAt = now
        };
        db.LogisticsOrders.Add(logisticsOrder);

        foreach (var (lot, productId, qty) in plannedReservations)
        {
            logisticsOrder.Reservations.Add(new LogisticsOrderReservation
            {
                LogisticsOrderId = logisticsOrder.Id,
                ProductId = productId,
                LotId = lot.Id,
                Quantity = qty,
                IsDeducted = false,
                CreatedAt = now
            });

            db.StockMovements.Add(new StockMovement
            {
                LotId = lot.Id,
                ProductId = productId,
                MovementType = StockMovementType.Reservation,
                QuantityDelta = qty,
                PreviousQuantity = lot.PhysicalQuantity,
                NewQuantity = lot.PhysicalQuantity,
                Reason = $"Reserva virtual na liberação financeira do pedido {order.OrderNumber}",
                ExternalReference = order.OrderNumber,
                UserId = actorId,
                OccurredAt = now
            });
        }

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "pedido",
            EntityId = order.Id,
            Action = "pagamento_confirmado_e_liberado",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                order.OrderNumber,
                order.PaymentReference,
                order.PaymentAmountReceived,
                logisticsOrderId = logisticsOrder.Id,
                reservedLots = plannedReservations.Count
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetLogisticsOrderAsync(logisticsOrder.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<LogisticsOrderView>> ListLogisticsOrdersAsync(
        string? status,
        CancellationToken cancellationToken)
    {
        var query = db.LogisticsOrders.AsNoTracking()
            .Include(o => o.Client)
            .Include(o => o.Reservations).ThenInclude(r => r.Product)
            .Include(o => o.Reservations).ThenInclude(r => r.Lot)
            .Include(o => o.Incidents).ThenInclude(i => i.CreatedByUser)
            .Include(o => o.Incidents).ThenInclude(i => i.ResolvedByUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<LogisticsOrderStatus>(status.Trim(), ignoreCase: true, out var parsed))
                throw new LogisticsValidationException("Status de ordem logística inválido.");
            query = query.Where(o => o.Status == parsed);
        }

        var rows = await query
            .OrderByDescending(o => o.Status == LogisticsOrderStatus.DeliveryIssue)
            .ThenByDescending(o => o.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        return rows.Select(ToOrderView).ToArray();
    }

    public async Task<LogisticsOrderView?> GetLogisticsOrderAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var row = await db.LogisticsOrders.AsNoTracking()
            .Include(o => o.Client)
            .Include(o => o.Reservations).ThenInclude(r => r.Product)
            .Include(o => o.Reservations).ThenInclude(r => r.Lot)
            .Include(o => o.Incidents).ThenInclude(i => i.CreatedByUser)
            .Include(o => o.Incidents).ThenInclude(i => i.ResolvedByUser)
            .SingleOrDefaultAsync(o => o.Id == id, cancellationToken);
        return row is null ? null : ToOrderView(row);
    }

    public async Task<LogisticsOrderView?> StartSeparationAsync(
        Guid logisticsOrderId,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var order = await db.LogisticsOrders
            .Include(o => o.Reservations).ThenInclude(r => r.Lot)
            .SingleOrDefaultAsync(o => o.Id == logisticsOrderId, cancellationToken);
        if (order is null) return null;

        if (order.Status != LogisticsOrderStatus.AwaitingSeparation)
            throw new LogisticsConflictException("A separação só pode ser iniciada para ordens com status 'Aguardando Separação'.");

        var now = DateTimeOffset.UtcNow;
        foreach (var res in order.Reservations.Where(r => !r.IsDeducted))
        {
            var lot = res.Lot ?? await db.WarehouseStockLots.SingleAsync(l => l.Id == res.LotId, cancellationToken);
            if (lot.PhysicalQuantity < res.Quantity || lot.ReservedQuantity < res.Quantity)
            {
                throw new LogisticsConflictException(
                    $"Inconsistência de saldo no lote {lot.LotNumber} ao iniciar a separação do pedido {order.OrderNumber}.");
            }

            var prevPhysical = lot.PhysicalQuantity;
            lot.PhysicalQuantity -= res.Quantity;
            lot.ReservedQuantity -= res.Quantity;
            lot.Revision++;
            lot.UpdatedAt = now;

            res.IsDeducted = true;
            res.DeductedAt = now;

            db.StockMovements.Add(new StockMovement
            {
                LotId = lot.Id,
                ProductId = res.ProductId,
                MovementType = StockMovementType.SeparationOutbound,
                QuantityDelta = -res.Quantity,
                PreviousQuantity = prevPhysical,
                NewQuantity = lot.PhysicalQuantity,
                Reason = $"Baixa física definitiva na separação do pedido {order.OrderNumber}",
                ExternalReference = order.OrderNumber,
                UserId = actorId,
                OccurredAt = now
            });
        }

        order.Status = LogisticsOrderStatus.InSeparation;
        order.SeparationStartedAt = now;
        order.SeparationStartedByUserId = actorId;
        order.Revision++;
        order.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "ordem_logistica",
            EntityId = order.Id,
            Action = "separacao_iniciada",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                order.OrderNumber,
                status = order.Status.ToString(),
                deductedLots = order.Reservations.Count
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetLogisticsOrderAsync(order.Id, cancellationToken);
    }

    public async Task<LogisticsOrderView?> ShipOrderAsync(
        Guid logisticsOrderId,
        Guid actorId,
        ShipLogisticsOrderRequest request,
        CancellationToken cancellationToken)
    {
        var carrier = string.IsNullOrWhiteSpace(request.CarrierName) ? null : request.CarrierName.Trim();
        if (carrier is null || carrier.Length > 160)
            throw new LogisticsValidationException("Informe o nome da transportadora externa (até 160 caracteres).");

        var tracking = string.IsNullOrWhiteSpace(request.TrackingCode) ? null : request.TrackingCode.Trim();
        if (tracking is null || tracking.Length > 120)
            throw new LogisticsValidationException("Informe o código de rastreio / AWB / BL (até 120 caracteres).");

        TransportModal? parsedModal = null;
        if (!string.IsNullOrWhiteSpace(request.Modal))
        {
            if (!Enum.TryParse<TransportModal>(request.Modal.Trim(), ignoreCase: true, out var modal))
                throw new LogisticsValidationException("Modal inválido. Use Air, Sea, Road ou Courier.");
            parsedModal = modal;
        }

        var order = await db.LogisticsOrders.SingleOrDefaultAsync(o => o.Id == logisticsOrderId, cancellationToken);
        if (order is null) return null;

        if (order.Status != LogisticsOrderStatus.InSeparation)
            throw new LogisticsConflictException("A expedição só pode ser registrada para ordens com status 'Em Separação'.");

        var now = DateTimeOffset.UtcNow;
        order.CarrierName = carrier;
        order.TrackingCode = tracking;
        order.Modal = parsedModal;
        order.EstimatedDeliveryDate = request.EstimatedDeliveryDate;
        order.ShippedAt = now;
        order.ShippedByUserId = actorId;
        order.Status = LogisticsOrderStatus.Shipped;
        order.Revision++;
        order.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "ordem_logistica",
            EntityId = order.Id,
            Action = "expedido",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                order.OrderNumber,
                order.CarrierName,
                order.TrackingCode,
                modal = order.Modal?.ToString(),
                order.EstimatedDeliveryDate
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetLogisticsOrderAsync(order.Id, cancellationToken);
    }

    public async Task<LogisticsOrderView?> DeliverOrderAsync(
        Guid logisticsOrderId,
        Guid actorId,
        DeliverLogisticsOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DeliveredDate is not { } deliveredDate)
            throw new LogisticsValidationException("Informe a data real de entrega ao cliente.");

        var pod = string.IsNullOrWhiteSpace(request.PodReference) ? null : request.PodReference.Trim();
        if (pod is null || pod.Length > 500)
            throw new LogisticsValidationException("Informe a referência do comprovante de entrega / POD (até 500 caracteres).");

        var order = await db.LogisticsOrders
            .Include(o => o.Incidents)
            .SingleOrDefaultAsync(o => o.Id == logisticsOrderId, cancellationToken);
        if (order is null) return null;

        if (order.Status == LogisticsOrderStatus.DeliveryIssue || order.Incidents.Any(i => !i.IsResolved))
            throw new LogisticsConflictException("Resolva todas as ocorrências abertas antes de concluir a entrega desta ordem.");

        if (order.Status != LogisticsOrderStatus.Shipped)
            throw new LogisticsConflictException("A entrega só pode ser concluída para ordens com status 'Expedido / Em Trânsito'.");

        var now = DateTimeOffset.UtcNow;
        order.DeliveredDate = deliveredDate;
        order.PodReference = pod;
        order.DeliveredByUserId = actorId;
        order.Status = LogisticsOrderStatus.Delivered;
        order.Revision++;
        order.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "ordem_logistica",
            EntityId = order.Id,
            Action = "entregue",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                order.OrderNumber,
                order.DeliveredDate,
                order.PodReference
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetLogisticsOrderAsync(order.Id, cancellationToken);
    }

    public async Task<LogisticsOrderView?> CreateIncidentAsync(
        Guid logisticsOrderId,
        Guid actorId,
        CreateLogisticsIncidentRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Type) ||
            !Enum.TryParse<LogisticsIncidentType>(request.Type.Trim(), ignoreCase: true, out var incidentType))
        {
            throw new LogisticsValidationException(
                "Tipo de ocorrência inválido. Use CustomsHold, ShipmentDelay, Documentation ou DamageOrLoss.");
        }

        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (description is null || description.Length > 2000)
            throw new LogisticsValidationException("Informe a descrição da ocorrência (até 2000 caracteres).");

        var actionPlan = string.IsNullOrWhiteSpace(request.ActionPlan) ? null : request.ActionPlan.Trim();
        if (actionPlan is null || actionPlan.Length > 2000)
            throw new LogisticsValidationException("Informe o plano de ação da ocorrência (até 2000 caracteres).");

        var order = await db.LogisticsOrders.SingleOrDefaultAsync(o => o.Id == logisticsOrderId, cancellationToken);
        if (order is null) return null;

        if (order.Status is not (LogisticsOrderStatus.Shipped or LogisticsOrderStatus.DeliveryIssue))
            throw new LogisticsConflictException("Ocorrências só podem ser registradas para cargas expedidas ou já em ocorrência.");

        var now = DateTimeOffset.UtcNow;
        var incident = new LogisticsIncident
        {
            LogisticsOrderId = order.Id,
            Type = incidentType,
            Description = description,
            ActionPlan = actionPlan,
            IsResolved = false,
            CreatedByUserId = actorId,
            CreatedAt = now
        };
        db.LogisticsIncidents.Add(incident);

        order.Status = LogisticsOrderStatus.DeliveryIssue;
        order.Revision++;
        order.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "ordem_logistica",
            EntityId = order.Id,
            Action = "ocorrencia_registrada",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                order.OrderNumber,
                incidentId = incident.Id,
                type = incident.Type.ToString(),
                incident.Description,
                incident.ActionPlan
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetLogisticsOrderAsync(order.Id, cancellationToken);
    }

    public async Task<LogisticsOrderView?> ResolveIncidentAsync(
        Guid logisticsOrderId,
        Guid incidentId,
        Guid actorId,
        ResolveLogisticsIncidentRequest request,
        CancellationToken cancellationToken)
    {
        var notes = string.IsNullOrWhiteSpace(request.ResolutionNotes) ? null : request.ResolutionNotes.Trim();
        if (notes is null || notes.Length > 2000)
            throw new LogisticsValidationException("Informe as notas de resolução da ocorrência (até 2000 caracteres).");

        var order = await db.LogisticsOrders
            .Include(o => o.Incidents)
            .SingleOrDefaultAsync(o => o.Id == logisticsOrderId, cancellationToken);
        if (order is null) return null;

        var incident = order.Incidents.SingleOrDefault(i => i.Id == incidentId);
        if (incident is null) return null;

        if (incident.IsResolved)
            throw new LogisticsConflictException("Esta ocorrência já foi resolvida.");

        var now = DateTimeOffset.UtcNow;
        incident.IsResolved = true;
        incident.ResolutionNotes = notes;
        incident.ResolvedByUserId = actorId;
        incident.ResolvedAt = now;

        if (order.Status == LogisticsOrderStatus.DeliveryIssue && !order.Incidents.Any(i => !i.IsResolved))
        {
            order.Status = LogisticsOrderStatus.Shipped;
        }
        order.Revision++;
        order.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "ordem_logistica",
            EntityId = order.Id,
            Action = "ocorrencia_resolvida",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                order.OrderNumber,
                incidentId = incident.Id,
                status = order.Status.ToString(),
                resolutionNotes = notes
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetLogisticsOrderAsync(order.Id, cancellationToken);
    }

    public async Task<LogisticsAlertsSummaryView> GetActiveAlertsAsync(CancellationToken cancellationToken)
    {
        var orders = await ListLogisticsOrdersAsync(LogisticsOrderStatus.DeliveryIssue.ToString(), cancellationToken);
        return new LogisticsAlertsSummaryView(orders.Count, orders);
    }

    private static LogisticsOrderView ToOrderView(LogisticsOrder o)
    {
        var items = JsonSerializer.Deserialize<List<LogisticsOrderItemSnapshot>>(o.ItemsSnapshotJson, JsonOptions) ?? [];
        var totalBoxes = items.Sum(i => i.EstimatedBoxes ?? 0);
        var totalVol = Math.Round(items.Sum(i => i.TotalVolumeM3 ?? 0m), 4, MidpointRounding.AwayFromZero);
        var totalWeight = Math.Round(items.Sum(i => i.TotalGrossWeightKg ?? 0m), 3, MidpointRounding.AwayFromZero);

        var reservations = o.Reservations
            .OrderBy(r => r.Lot?.ExpirationDate is null ? 1 : 0)
            .ThenBy(r => r.Lot?.ExpirationDate)
            .ThenBy(r => r.Lot?.LotNumber, StringComparer.Ordinal)
            .Select(r => new LogisticsOrderReservationView(
                r.Id,
                r.ProductId,
                r.Product?.Name ?? string.Empty,
                r.LotId,
                r.Lot?.LotNumber ?? string.Empty,
                r.Lot?.ExpirationDate,
                r.Quantity,
                r.IsDeducted,
                r.DeductedAt))
            .ToArray();

        var incidents = o.Incidents
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new LogisticsIncidentView(
                i.Id,
                i.LogisticsOrderId,
                i.Type.ToString(),
                i.Description,
                i.ActionPlan,
                i.IsResolved,
                i.ResolutionNotes,
                i.ResolvedByUserId,
                i.ResolvedByUser?.Name,
                i.ResolvedAt,
                i.CreatedByUserId,
                i.CreatedByUser?.Name ?? string.Empty,
                i.CreatedAt))
            .ToArray();

        return new LogisticsOrderView(
            o.Id,
            o.SalesOrderId,
            o.OrderNumber,
            o.ClientId,
            o.Client?.CompanyName ?? string.Empty,
            o.Status.ToString(),
            o.DestinationCountry,
            o.ShippingAddress,
            o.CarrierName,
            o.TrackingCode,
            o.Modal?.ToString(),
            o.SeparationStartedAt,
            o.ShippedAt,
            o.EstimatedDeliveryDate,
            o.DeliveredDate,
            o.PodReference,
            o.Revision,
            incidents.Count(i => !i.IsResolved),
            totalBoxes,
            totalVol,
            totalWeight,
            o.CreatedAt,
            o.UpdatedAt,
            items,
            reservations,
            incidents);
    }
}
