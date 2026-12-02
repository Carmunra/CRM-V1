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
    string? Status = null);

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
    Guid ResponsibleUserId,
    string ResponsibleUserName,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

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
    public async Task<IReadOnlyList<ClientResponse>> ListAsync(string? search, CancellationToken cancellationToken)
    {
        var clients = db.Clients.AsNoTracking().Include(client => client.ResponsibleUser).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            clients = clients.Where(client => client.CompanyName.ToLower().Contains(term) ||
                (client.ContactName != null && client.ContactName.ToLower().Contains(term)) ||
                (client.ContactEmail != null && client.ContactEmail.ToLower().Contains(term)) ||
                client.ContactPhone.ToLower().Contains(term));
        }

        return (await clients.OrderBy(client => client.CompanyName).ToListAsync(cancellationToken))
            .Select(ToResponse).ToArray();
    }

    public async Task<ClientResponse?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Clients.AsNoTracking().Include(client => client.ResponsibleUser)
            .Where(client => client.Id == id).Select(client => new ClientResponse(
                client.Id, client.CompanyName, client.Country, client.TaxId, client.BillingAddress,
                client.ShippingAddress, client.ContactName, client.ContactEmail, client.ContactPhone,
                client.Instagram, client.Website, client.InstagramFollowers, client.InstagramFollowersUpdatedAt,
                client.SupplierType.HasValue ? client.SupplierType.Value.ToString() : null, client.Status.ToString(), client.ResponsibleUserId,
                client.ResponsibleUser!.Name, client.CreatedAt, client.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<ClientResponse> CreateAsync(
        Guid actorId, ClientWriteRequest request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Status) &&
            !string.Equals(request.Status, nameof(ClientStatus.Lead), StringComparison.OrdinalIgnoreCase))
            throw new ClientValidationException("Todo novo cadastro começa com status Lead.");
        var input = Validate(request, ClientStatus.Lead);
        await EnsureActiveSalesUserAsync(input.ResponsibleUserId, "responsible", cancellationToken);
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);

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
        Guid actorId, Guid id, ClientWriteRequest request, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        var client = await db.Clients.Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (client is null) return null;

        var input = Validate(request, client.Status);
        await EnsureActiveSalesUserAsync(input.ResponsibleUserId, "responsible", cancellationToken);
        var previous = Snapshot(client);
        var followersChanged = client.InstagramFollowers != input.InstagramFollowers;
        var statusChanged = client.Status != input.Status;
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
        client.ResponsibleUserId = input.ResponsibleUserId;
        client.UpdatedAt = DateTimeOffset.UtcNow;
        db.AuditLogs.Add(CreateAudit(actorId, client, statusChanged ? "status_alterado" : "atualizado",
            previous, Snapshot(client)));
        await db.SaveChangesAsync(cancellationToken);
        client.ResponsibleUser = await db.Users.AsNoTracking()
            .SingleAsync(user => user.Id == client.ResponsibleUserId, cancellationToken);
        return ToResponse(client);
    }

    public async Task<IReadOnlyList<ClientInteractionResponse>?> ListInteractionsAsync(
        Guid actorId, Guid clientId, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        if (!await db.Clients.AsNoTracking().AnyAsync(client => client.Id == clientId, cancellationToken))
            return null;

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
        Guid actorId, Guid clientId, ClientInteractionRequest request, CancellationToken cancellationToken)
    {
        await EnsureAuthorizedActorAsync(actorId, cancellationToken);
        if (!await db.Clients.AsNoTracking().AnyAsync(client => client.Id == clientId, cancellationToken))
            return null;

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

    private static ValidatedClient Validate(ClientWriteRequest request, ClientStatus currentStatus)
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

        return new ValidatedClient(
            companyName, contactName, email, phone, instagram, website, followers,
            supplierType, status, request.ResponsibleUserId,
            Optional(request.Country, 100, "País"), Optional(request.TaxId, 80, "Tax ID"),
            Optional(request.BillingAddress, 500, "Endereço de faturamento"),
            Optional(request.ShippingAddress, 500, "Endereço de entrega"));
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
        client.ResponsibleUserId
    }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

    private static ClientResponse ToResponse(Client client) => new(
        client.Id, client.CompanyName, client.Country, client.TaxId, client.BillingAddress,
        client.ShippingAddress, client.ContactName, client.ContactEmail, client.ContactPhone,
        client.Instagram, client.Website, client.InstagramFollowers, client.InstagramFollowersUpdatedAt,
        client.SupplierType?.ToString(), client.Status.ToString(), client.ResponsibleUserId,
        client.ResponsibleUser?.Name ?? string.Empty, client.CreatedAt, client.UpdatedAt);

    private sealed record ValidatedClient(
        string CompanyName, string? ContactName, string? ContactEmail, string ContactPhone,
        string? Instagram, string? Website, long InstagramFollowers, SupplierType? SupplierType,
        ClientStatus Status, Guid ResponsibleUserId, string? Country, string? TaxId,
        string? BillingAddress, string? ShippingAddress);
}

public sealed class ClientValidationException(string message) : Exception(message);
