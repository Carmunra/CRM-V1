using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Clients;

public sealed record ClientWriteRequest(
    string CompanyName,
    string ContactPhone,
    Guid ResponsibleUserId,
    string? ContactName = null,
    string? ContactEmail = null,
    string? Instagram = null,
    string? Website = null,
    long? InstagramFollowers = null,
    string? SupplierType = null,
    string? Country = null,
    string? TaxId = null,
    string? BillingAddress = null,
    string? ShippingAddress = null,
    string? Status = null,
    string? Priority = null,
    string? ProductsWorked = null,
    string? NextAction = null,
    DateOnly? NextContactDate = null,
    string? AccountTier = null,
    string? OfferedProducts = null,
    string? Notes = null);

public sealed record ClientFollowUpRequest(
    string? NextAction,
    DateOnly? NextContactDate,
    string? Priority = null,
    string? ProductsWorked = null,
    string? AccountTier = null,
    string? OfferedProducts = null,
    string? Notes = null);

public sealed record TransferClientRequest(Guid ResponsibleUserId);

public sealed record CommercialSellerSummary(
    Guid Id,
    string Name,
    string Email,
    string Profile,
    bool IsGlobalMaster);

public sealed record ClientResponse(
    Guid Id,
    string CompanyName,
    string? Country,
    string? TaxId,
    string? BillingAddress,
    string? ShippingAddress,
    string? ContactName,
    string? ContactEmail,
    string ContactPhone,
    string? Instagram,
    string? Website,
    long InstagramFollowers,
    DateTimeOffset InstagramFollowersUpdatedAt,
    string? SupplierType,
    string Status,
    string Priority,
    string? ProductsWorked,
    string? NextAction,
    DateOnly? NextContactDate,
    Guid ResponsibleUserId,
    string ResponsibleUserName,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? AccountTier = null,
    string? OfferedProducts = null,
    string? Notes = null,
    DateTimeOffset? ArchivedAt = null);

public sealed record ClientInteractionRequest(
    string? Channel,
    DateOnly? ContactDate,
    string? Notes);

public sealed record ClientInteractionResponse(
    Guid Id,
    Guid ClientId,
    string Channel,
    DateOnly ContactDate,
    string Notes,
    string Author,
    DateTimeOffset CreatedAt);

public sealed class ClientService(CrmDbContext db)
{
    private static readonly string[] ValidPriorities = ["A", "B", "C", "D", "E"];

    public async Task<IReadOnlyList<CommercialSellerSummary>> ListCommercialSellersAsync(
        CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .Where(user => user.IsActive && (user.Department == UserDepartments.Sales || user.IsGlobalMaster))
            .OrderBy(user => user.Name)
            .Select(user => new CommercialSellerSummary(
                user.Id, user.Name, user.Email, user.Profile, user.IsGlobalMaster))
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyList<ClientResponse>> ListAsync(
        Guid actorId, bool canViewAll, string? search, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var clients = db.Clients.AsNoTracking().Include(client => client.ResponsibleUser).AsQueryable();
        if (!includeArchived)
        {
            clients = clients.Where(client => client.ArchivedAt == null);
        }
        if (!canViewAll)
        {
            clients = clients.Where(client => client.ResponsibleUserId == actorId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmed = search.Trim();
            var term = (trimmed.Length > 200 ? trimmed[..200] : trimmed).ToLowerInvariant();
            clients = clients.Where(client => client.CompanyName.ToLower().Contains(term) ||
                (client.ContactName != null && client.ContactName.ToLower().Contains(term)) ||
                (client.ContactEmail != null && client.ContactEmail.ToLower().Contains(term)) ||
                (client.Country != null && client.Country.ToLower().Contains(term)) ||
                (client.ProductsWorked != null && client.ProductsWorked.ToLower().Contains(term)) ||
                (client.OfferedProducts != null && client.OfferedProducts.ToLower().Contains(term)) ||
                (client.Notes != null && client.Notes.ToLower().Contains(term)) ||
                client.ContactPhone.ToLower().Contains(term));
        }

        return (await clients.OrderBy(client => client.Priority).ThenBy(client => client.CompanyName).ToListAsync(cancellationToken))
            .Select(ToResponse).ToArray();
    }

    public async Task<ClientResponse?> GetAsync(
        Guid actorId, bool canViewAll, Guid id, CancellationToken cancellationToken)
    {
        var client = await db.Clients.AsNoTracking().Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (client is null) return null;
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode visualizar clientes da sua própria carteira.");
        return ToResponse(client);
    }

    public async Task<ClientResponse> CreateAsync(
        Guid actorId, bool canViewAll, ClientWriteRequest request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Status) &&
            !string.Equals(request.Status, nameof(ClientStatus.Lead), StringComparison.OrdinalIgnoreCase))
            throw new ClientValidationException("Todo novo cadastro começa com status Lead.");

        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        if (!canViewAll && request.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Vendedores só podem cadastrar clientes atribuídos à própria carteira.");

        var input = Validate(request, ClientStatus.Lead, "C");
        await EnsureActiveSalesUserAsync(input.ResponsibleUserId, "responsible", cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var client = new Client
        {
            CompanyName = input.CompanyName,
            Country = input.Country,
            TaxId = input.TaxId,
            BillingAddress = input.BillingAddress,
            ShippingAddress = input.ShippingAddress,
            ContactName = input.ContactName,
            ContactEmail = input.ContactEmail,
            ContactPhone = input.ContactPhone,
            Instagram = input.Instagram,
            Website = input.Website,
            InstagramFollowers = input.InstagramFollowers,
            InstagramFollowersUpdatedAt = now,
            SupplierType = input.SupplierType,
            Status = ClientStatus.Lead,
            Priority = input.Priority,
            AccountTier = input.AccountTier,
            ProductsWorked = input.ProductsWorked,
            OfferedProducts = input.OfferedProducts,
            Notes = input.Notes,
            NextAction = input.NextAction,
            NextContactDate = input.NextContactDate,
            ResponsibleUserId = input.ResponsibleUserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Clients.Add(client);
        db.AuditLogs.Add(CreateAudit(actorId, client, "criado", null, Snapshot(client)));
        await db.SaveChangesAsync(cancellationToken);
        client.ResponsibleUser = await db.Users.AsNoTracking()
            .SingleAsync(user => user.Id == client.ResponsibleUserId, cancellationToken);
        return ToResponse(client);
    }

    public async Task<ClientResponse?> UpdateAsync(
        Guid actorId, bool canViewAll, Guid id, ClientWriteRequest request, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        var client = await db.Clients.Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (client is null) return null;
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode editar clientes da sua própria carteira.");
        if (!canViewAll && request.ResponsibleUserId != client.ResponsibleUserId)
            throw new UnauthorizedAccessException("Apenas a gerência comercial pode transferir um cliente para outro vendedor.");

        var input = Validate(request, client.Status, client.Priority);
        await EnsureActiveSalesUserAsync(input.ResponsibleUserId, "responsible", cancellationToken);
        var previous = Snapshot(client);
        var followersChanged = client.InstagramFollowers != input.InstagramFollowers;
        var statusChanged = client.Status != input.Status;
        var transferred = client.ResponsibleUserId != input.ResponsibleUserId;

        client.CompanyName = input.CompanyName;
        client.Country = input.Country;
        client.TaxId = input.TaxId;
        client.BillingAddress = input.BillingAddress;
        client.ShippingAddress = input.ShippingAddress;
        client.ContactName = input.ContactName;
        client.ContactEmail = input.ContactEmail;
        client.ContactPhone = input.ContactPhone;
        client.Instagram = input.Instagram;
        client.Website = input.Website;
        client.InstagramFollowers = input.InstagramFollowers;
        if (followersChanged) client.InstagramFollowersUpdatedAt = DateTimeOffset.UtcNow;
        client.SupplierType = input.SupplierType;
        client.Status = input.Status;
        client.Priority = input.Priority;
        client.AccountTier = input.AccountTier;
        client.ProductsWorked = input.ProductsWorked;
        client.OfferedProducts = input.OfferedProducts;
        client.Notes = input.Notes;
        client.NextAction = input.NextAction;
        client.NextContactDate = input.NextContactDate;
        client.ResponsibleUserId = input.ResponsibleUserId;
        client.UpdatedAt = DateTimeOffset.UtcNow;

        if (transferred)
        {
            await PropagateTransferAsync(client.Id, input.ResponsibleUserId, cancellationToken);
        }

        if (input.NextContactDate is not null)
        {
            await SyncOpenOpportunityFollowUpAsync(client.Id, input.NextContactDate, cancellationToken);
        }

        var action = transferred ? "transferido" : statusChanged ? "status_alterado" : "atualizado";
        db.AuditLogs.Add(CreateAudit(actorId, client, action, previous, Snapshot(client)));
        await db.SaveChangesAsync(cancellationToken);
        client.ResponsibleUser = await db.Users.AsNoTracking()
            .SingleAsync(user => user.Id == client.ResponsibleUserId, cancellationToken);
        return ToResponse(client);
    }

    public async Task<ClientResponse?> UpdateFollowUpAsync(
        Guid actorId, bool canViewAll, Guid id, ClientFollowUpRequest request, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        var client = await db.Clients.Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (client is null) return null;
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode atualizar clientes da sua própria carteira.");

        var previous = Snapshot(client);
        client.NextAction = Optional(request.NextAction, 500, "Próxima ação");
        client.NextContactDate = request.NextContactDate;
        if (request.Priority is not null)
        {
            client.Priority = NormalizePriority(request.Priority, client.Priority);
        }
        if (request.ProductsWorked is not null)
        {
            client.ProductsWorked = Optional(request.ProductsWorked, 1000, "Produtos que trabalha");
        }
        if (request.AccountTier is not null)
        {
            client.AccountTier = ParseOptionalAccountTier(request.AccountTier);
        }
        if (request.OfferedProducts is not null)
        {
            client.OfferedProducts = Optional(request.OfferedProducts, 1000, "Produtos ofertados");
        }
        if (request.Notes is not null)
        {
            client.Notes = Optional(request.Notes, 4000, "Observações");
        }
        client.UpdatedAt = DateTimeOffset.UtcNow;

        await SyncOpenOpportunityFollowUpAsync(client.Id, client.NextContactDate, cancellationToken);

        db.AuditLogs.Add(CreateAudit(actorId, client, "followup_atualizado", previous, Snapshot(client)));
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(client);
    }

    public async Task<ClientResponse?> SetArchivedAsync(
        Guid actorId, bool canViewAll, Guid id, bool archive, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        var client = await db.Clients.Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (client is null) return null;
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode arquivar clientes da sua própria carteira.");

        var previous = Snapshot(client);
        var now = DateTimeOffset.UtcNow;
        client.ArchivedAt = archive ? now : null;
        client.UpdatedAt = now;

        db.AuditLogs.Add(CreateAudit(actorId, client, archive ? "arquivado" : "restaurado", previous, Snapshot(client)));
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(client);
    }

    public async Task<ClientResponse?> TransferAsync(
        Guid actorId, Guid id, Guid newResponsibleUserId, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        await EnsureActiveSalesUserAsync(newResponsibleUserId, "responsible", cancellationToken);

        var client = await db.Clients.Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (client is null) return null;

        var previous = Snapshot(client);
        client.ResponsibleUserId = newResponsibleUserId;
        client.UpdatedAt = DateTimeOffset.UtcNow;

        await PropagateTransferAsync(client.Id, newResponsibleUserId, cancellationToken);

        db.AuditLogs.Add(CreateAudit(actorId, client, "transferido", previous, Snapshot(client)));
        await db.SaveChangesAsync(cancellationToken);
        client.ResponsibleUser = await db.Users.AsNoTracking()
            .SingleAsync(user => user.Id == client.ResponsibleUserId, cancellationToken);
        return ToResponse(client);
    }

    public async Task<Guid?> EnsurePrimaryOpportunityAsync(
        Guid actorId, bool canViewAll, Guid clientId, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        var client = await db.Clients.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == clientId, cancellationToken);
        if (client is null) return null;
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode acessar clientes da sua própria carteira.");

        var existingId = await db.Opportunities.AsNoTracking()
            .Where(opp => opp.ClientId == clientId)
            .OrderByDescending(opp => opp.Stage != OpportunityStage.Closed && opp.Stage != OpportunityStage.Won)
            .ThenByDescending(opp => opp.CreatedAt)
            .Select(opp => (Guid?)opp.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existingId.HasValue) return existingId.Value;

        var now = DateTimeOffset.UtcNow;
        var opportunity = new Opportunity
        {
            ClientId = client.Id,
            ResponsibleUserId = client.ResponsibleUserId,
            Title = client.NextAction ?? $"Atendimento comercial · {client.CompanyName}",
            DestinationCountry = client.Country,
            FollowUpDate = client.NextContactDate,
            Stage = OpportunityStage.Prospecting,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Opportunities.Add(opportunity);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "oportunidade",
            EntityId = opportunity.Id,
            Action = "criado",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                opportunity.ClientId,
                opportunity.ResponsibleUserId,
                opportunity.Title,
                opportunity.DestinationCountry,
                stage = opportunity.Stage.ToString()
            }, new JsonSerializerOptions(JsonSerializerDefaults.Web)))
        });
        await db.SaveChangesAsync(cancellationToken);
        return opportunity.Id;
    }

    public async Task<IReadOnlyList<ClientInteractionResponse>?> ListInteractionsAsync(
        Guid actorId, bool canViewAll, Guid clientId, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        var client = await db.Clients.AsNoTracking()
            .Where(item => item.Id == clientId)
            .Select(item => new { item.Id, item.ResponsibleUserId })
            .SingleOrDefaultAsync(cancellationToken);
        if (client is null) return null;
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode visualizar o histórico de clientes da sua carteira.");

        var items = await db.ClientInteractions.AsNoTracking()
            .Where(item => item.ClientId == clientId)
            .Include(item => item.User)
            .OrderByDescending(item => item.ContactDate)
            .ThenByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return items.Select(item => new ClientInteractionResponse(
            item.Id,
            item.ClientId,
            item.Channel.ToString(),
            item.ContactDate,
            item.Notes,
            item.User?.Name ?? string.Empty,
            item.CreatedAt)).ToArray();
    }

    public async Task<ClientInteractionResponse?> RecordInteractionAsync(
        Guid actorId, bool canViewAll, Guid clientId, ClientInteractionRequest request, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        var client = await db.Clients.AsNoTracking()
            .Where(item => item.Id == clientId)
            .Select(item => new { item.Id, item.ResponsibleUserId })
            .SingleOrDefaultAsync(cancellationToken);
        if (client is null) return null;
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode registrar contatos em clientes da sua carteira.");

        var normalizedChannel = request.Channel?.Trim();
        if (!Enum.GetNames<OpportunityContactChannel>().Contains(normalizedChannel, StringComparer.Ordinal) ||
            !Enum.TryParse<OpportunityContactChannel>(normalizedChannel, ignoreCase: false, out var parsedChannel) ||
            !Enum.IsDefined(parsedChannel))
            throw new ClientValidationException("Selecione um canal de contato válido.");

        var notes = Required(request.Notes, 4000, "Registro do contato");
        var contactDate = request.ContactDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var actorName = await db.Users.AsNoTracking()
            .Where(user => user.Id == actorId)
            .Select(user => user.Name)
            .SingleAsync(cancellationToken);

        var interaction = new ClientInteraction
        {
            ClientId = clientId,
            UserId = actorId,
            Channel = parsedChannel,
            ContactDate = contactDate,
            Notes = notes,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.ClientInteractions.Add(interaction);
        await db.SaveChangesAsync(cancellationToken);

        return new ClientInteractionResponse(
            interaction.Id,
            interaction.ClientId,
            interaction.Channel.ToString(),
            interaction.ContactDate,
            interaction.Notes,
            actorName,
            interaction.CreatedAt);
    }

    private async Task PropagateTransferAsync(Guid clientId, Guid newResponsibleUserId, CancellationToken cancellationToken)
    {
        var opportunities = await db.Opportunities
            .Where(opp => opp.ClientId == clientId)
            .ToListAsync(cancellationToken);
        foreach (var opp in opportunities)
        {
            opp.ResponsibleUserId = newResponsibleUserId;
            opp.UpdatedAt = DateTimeOffset.UtcNow;
        }

        var oppIds = opportunities.Select(opp => opp.Id).ToArray();
        if (oppIds.Length > 0)
        {
            var proposals = await db.Proposals
                .Where(p => oppIds.Contains(p.OpportunityId))
                .ToListAsync(cancellationToken);
            foreach (var proposal in proposals)
            {
                proposal.ResponsibleUserId = newResponsibleUserId;
                proposal.UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        var orders = await db.SalesOrders
            .Where(o => o.ClientId == clientId)
            .ToListAsync(cancellationToken);
        foreach (var order in orders)
        {
            order.ResponsibleUserId = newResponsibleUserId;
        }
    }

    private async Task SyncOpenOpportunityFollowUpAsync(Guid clientId, DateOnly? nextContactDate, CancellationToken cancellationToken)
    {
        var openOpps = await db.Opportunities
            .Where(opp => opp.ClientId == clientId &&
                opp.Stage != OpportunityStage.Won &&
                opp.Stage != OpportunityStage.Closed)
            .ToListAsync(cancellationToken);
        foreach (var opp in openOpps)
        {
            opp.FollowUpDate = nextContactDate;
            opp.UpdatedAt = DateTimeOffset.UtcNow;
        }
    }

    private async Task EnsureActiveSalesUserAsync(Guid userId, string role, CancellationToken cancellationToken)
    {
        var valid = await db.Users.AsNoTracking().AnyAsync(user => user.Id == userId && user.IsActive &&
            (user.Department == UserDepartments.Sales || user.IsGlobalMaster), cancellationToken);
        if (!valid)
            throw new ClientValidationException(role == "actor"
                ? "Usuário autenticado não é um membro ativo de VENDAS."
                : "O responsável deve ser um usuário ativo de VENDAS ou Master Global.");
    }

    private async Task EnsureAuthorizedActorAsync(Guid actorId, CancellationToken cancellationToken)
    {
        var valid = await db.Users.AsNoTracking().AnyAsync(user => user.Id == actorId && user.IsActive &&
            (user.Department == UserDepartments.Sales || user.IsGlobalMaster), cancellationToken);
        if (!valid)
            throw new ClientValidationException("Usuário autenticado não tem acesso ao diretório de clientes.");
    }

    private static ValidatedClient Validate(ClientWriteRequest request, ClientStatus currentStatus, string currentPriority)
    {
        var companyName = Required(request.CompanyName, 200, "Empresa");
        var contactName = Optional(request.ContactName, 160, "Contato responsável");
        var email = NormalizeOptionalEmail(request.ContactEmail);
        var phone = Required(request.ContactPhone, 40, "Telefone");
        var instagram = NormalizeOptionalInstagram(request.Instagram);
        var website = NormalizeOptionalWebUrl(request.Website, "Site", 1000);
        var followers = request.InstagramFollowers ?? 0;
        if (followers < 0)
            throw new ClientValidationException("Seguidores do Instagram deve ser um inteiro não negativo.");

        SupplierType? supplierType = null;
        if (!string.IsNullOrWhiteSpace(request.SupplierType))
        {
            if (!Enum.TryParse<SupplierType>(request.SupplierType.Trim(), true, out var parsedSupplier) ||
                !Enum.IsDefined(parsedSupplier) || !Enum.GetNames<SupplierType>()
                    .Contains(request.SupplierType.Trim(), StringComparer.OrdinalIgnoreCase))
                throw new ClientValidationException("Tipo de fornecedor inválido.");
            supplierType = parsedSupplier;
        }

        var status = currentStatus;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<ClientStatus>(request.Status, true, out status) || !Enum.IsDefined(status) ||
                !Enum.GetNames<ClientStatus>().Contains(request.Status, StringComparer.OrdinalIgnoreCase))
                throw new ClientValidationException("Status inválido.");
            if (currentStatus == ClientStatus.Customer && status == ClientStatus.Lead)
                throw new ClientValidationException("Um Cliente não pode voltar ao status Lead.");
        }

        var priority = NormalizePriority(request.Priority, currentPriority);
        var accountTier = ParseOptionalAccountTier(request.AccountTier);

        return new ValidatedClient(
            companyName, contactName, email, phone, instagram, website, followers,
            supplierType, status, priority, accountTier,
            Optional(request.ProductsWorked, 1000, "Produtos que trabalha"),
            Optional(request.OfferedProducts, 1000, "Produtos ofertados"),
            Optional(request.Notes, 4000, "Observações"),
            Optional(request.NextAction, 500, "Próxima ação"),
            request.NextContactDate,
            request.ResponsibleUserId,
            Optional(request.Country, 100, "País"), Optional(request.TaxId, 80, "Tax ID"),
            Optional(request.BillingAddress, 500, "Endereço de faturamento"),
            Optional(request.ShippingAddress, 500, "Endereço de entrega"));
    }

    private static ClientAccountTier? ParseOptionalAccountTier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (!Enum.TryParse<ClientAccountTier>(trimmed, true, out var parsed) ||
            !Enum.IsDefined(parsed) ||
            !Enum.GetNames<ClientAccountTier>().Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            throw new ClientValidationException("Nível de conta inválido. Use Key, Medium ou Unknown.");
        return parsed;
    }

    private static string NormalizePriority(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var upper = value.Trim().ToUpperInvariant();
        if (!ValidPriorities.Contains(upper, StringComparer.Ordinal))
            throw new ClientValidationException("Prioridade inválida. Use A, B, C, D ou E.");
        return upper;
    }

    private static string Required(string? value, int maxLength, string label)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            throw new ClientValidationException($"{label} é obrigatório e deve ter até {maxLength} caracteres.");
        return normalized;
    }

    private static string? Optional(string? value, int maxLength, string label)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized?.Length > maxLength)
            throw new ClientValidationException($"{label} deve ter até {maxLength} caracteres.");
        return normalized;
    }

    private static string? NormalizeOptionalEmail(string? value)
    {
        var email = Optional(value, 254, "E-mail")?.ToLowerInvariant();
        if (email is null) return null;
        try
        {
            if (!string.Equals(new MailAddress(email).Address, email, StringComparison.OrdinalIgnoreCase))
                throw new FormatException();
        }
        catch (FormatException)
        {
            throw new ClientValidationException("E-mail inválido.");
        }
        return email;
    }

    private static string? NormalizeOptionalInstagram(string? value)
    {
        var instagram = Optional(value, 500, "Instagram");
        if (instagram is null) return null;
        if (instagram.StartsWith('@') && instagram.Length > 1 &&
            instagram[1..].All(character => char.IsLetterOrDigit(character) || character is '.' or '_'))
            return instagram;
        return NormalizeOptionalWebUrl(instagram, "Instagram", 500);
    }

    private static string? NormalizeOptionalWebUrl(string? value, string label, int maxLength)
    {
        var input = Optional(value, maxLength, label);
        if (input is null) return null;
        if (!input.Contains("://", StringComparison.Ordinal)) input = $"https://{input}";
        if (!Uri.TryCreate(input, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host))
            throw new ClientValidationException($"{label} deve ser um endereço web válido.");
        return uri.ToString().TrimEnd('/');
    }

    private static AuditLog CreateAudit(Guid actorId, Client client, string action, JsonDocument? previous, JsonDocument next) => new()
    {
        UserId = actorId,
        Entity = "cliente",
        EntityId = client.Id,
        Action = action,
        PreviousData = previous,
        NewData = next
    };

    private static JsonDocument Snapshot(Client client) => JsonDocument.Parse(JsonSerializer.Serialize(new
    {
        client.CompanyName,
        client.Country,
        client.TaxId,
        client.BillingAddress,
        client.ShippingAddress,
        client.ContactName,
        client.ContactEmail,
        client.ContactPhone,
        client.Instagram,
        client.Website,
        client.InstagramFollowers,
        supplierType = client.SupplierType?.ToString(),
        status = client.Status.ToString(),
        client.Priority,
        accountTier = client.AccountTier?.ToString(),
        client.ProductsWorked,
        client.OfferedProducts,
        client.Notes,
        client.NextAction,
        client.NextContactDate,
        client.ArchivedAt,
        client.ResponsibleUserId
    }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

    private static ClientResponse ToResponse(Client client) => new(
        client.Id, client.CompanyName, client.Country, client.TaxId, client.BillingAddress,
        client.ShippingAddress, client.ContactName, client.ContactEmail, client.ContactPhone,
        client.Instagram, client.Website, client.InstagramFollowers, client.InstagramFollowersUpdatedAt,
        client.SupplierType?.ToString(), client.Status.ToString(), client.Priority,
        client.ProductsWorked, client.NextAction, client.NextContactDate, client.ResponsibleUserId,
        client.ResponsibleUser?.Name ?? string.Empty, client.CreatedAt, client.UpdatedAt,
        client.AccountTier?.ToString(), client.OfferedProducts, client.Notes, client.ArchivedAt);

    private sealed record ValidatedClient(
        string CompanyName, string? ContactName, string? ContactEmail, string ContactPhone,
        string? Instagram, string? Website, long InstagramFollowers, SupplierType? SupplierType,
        ClientStatus Status, string Priority, ClientAccountTier? AccountTier, string? ProductsWorked,
        string? OfferedProducts, string? Notes, string? NextAction,
        DateOnly? NextContactDate, Guid ResponsibleUserId, string? Country, string? TaxId,
        string? BillingAddress, string? ShippingAddress);
}

public sealed class ClientValidationException(string message) : Exception(message);
