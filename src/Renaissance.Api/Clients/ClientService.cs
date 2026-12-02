using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Clients;

public sealed record ClientWriteRequest(
    string CompanyName,
    string ContactName,
    string ContactEmail,
    string ContactPhone,
    string Instagram,
    string Website,
    long InstagramFollowers,
    string SupplierType,
    Guid ResponsibleUserId,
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
    string ContactName,
    string ContactEmail,
    string ContactPhone,
    string Instagram,
    string Website,
    long InstagramFollowers,
    DateTimeOffset InstagramFollowersUpdatedAt,
    string SupplierType,
    string Status,
    Guid ResponsibleUserId,
    string ResponsibleUserName,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed class ClientService(CrmDbContext db)
{
    public async Task<IReadOnlyList<ClientResponse>> ListAsync(string? search, CancellationToken cancellationToken)
    {
        var clients = db.Clients.AsNoTracking().Include(client => client.ResponsibleUser).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            clients = clients.Where(client => client.CompanyName.ToLower().Contains(term) ||
                client.ContactName.ToLower().Contains(term) || client.ContactEmail.ToLower().Contains(term));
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
                client.SupplierType.ToString(), client.Status.ToString(), client.ResponsibleUserId,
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
        var contactName = Required(request.ContactName, 160, "Contato responsável");
        var email = NormalizeEmail(request.ContactEmail);
        var phone = Required(request.ContactPhone, 40, "Telefone");
        var instagram = NormalizeInstagram(request.Instagram);
        var website = NormalizeWebUrl(request.Website, "Site", 1000);
        if (request.InstagramFollowers < 0)
            throw new ClientValidationException("Seguidores do Instagram deve ser um inteiro não negativo.");
        if (!Enum.TryParse<SupplierType>(request.SupplierType, true, out var supplierType) ||
            !Enum.IsDefined(supplierType) || !Enum.GetNames<SupplierType>()
                .Contains(request.SupplierType, StringComparer.OrdinalIgnoreCase))
            throw new ClientValidationException("Tipo de fornecedor inválido.");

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
            companyName, contactName, email, phone, instagram, website, request.InstagramFollowers,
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

    private static string NormalizeEmail(string? value)
    {
        var email = Required(value, 254, "E-mail").ToLowerInvariant();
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

    private static string NormalizeInstagram(string? value)
    {
        var instagram = Required(value, 500, "Instagram");
        if (instagram.StartsWith('@') && instagram.Length > 1 &&
            instagram[1..].All(character => char.IsLetterOrDigit(character) || character is '.' or '_'))
            return instagram;
        return NormalizeWebUrl(instagram, "Instagram", 500);
    }

    private static string NormalizeWebUrl(string? value, string label, int maxLength)
    {
        var input = Required(value, maxLength, label);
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
        supplierType = client.SupplierType.ToString(),
        status = client.Status.ToString(),
        client.ResponsibleUserId
    }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

    private static ClientResponse ToResponse(Client client) => new(
        client.Id, client.CompanyName, client.Country, client.TaxId, client.BillingAddress,
        client.ShippingAddress, client.ContactName, client.ContactEmail, client.ContactPhone,
        client.Instagram, client.Website, client.InstagramFollowers, client.InstagramFollowersUpdatedAt,
        client.SupplierType.ToString(), client.Status.ToString(), client.ResponsibleUserId,
        client.ResponsibleUser?.Name ?? string.Empty, client.CreatedAt, client.UpdatedAt);

    private sealed record ValidatedClient(
        string CompanyName, string ContactName, string ContactEmail, string ContactPhone,
        string Instagram, string Website, long InstagramFollowers, SupplierType SupplierType,
        ClientStatus Status, Guid ResponsibleUserId, string? Country, string? TaxId,
        string? BillingAddress, string? ShippingAddress);
}

public sealed class ClientValidationException(string message) : Exception(message);
