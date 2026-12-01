using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Company;

public sealed record SaveCompanySettingsRequest(
    string? LegalName,
    string? TradeName = null,
    string? TaxId = null,
    string? StateRegistration = null,
    string? Address = null,
    string? Phone = null,
    string? ContactEmail = null,
    string? InternationalBankDetails = null,
    string? LogoUrl = null);

public sealed record CompanySettingsView(
    Guid Id,
    string LegalName,
    string? TradeName,
    string? TaxId,
    string? StateRegistration,
    string? Address,
    string? Phone,
    string? ContactEmail,
    string? InternationalBankDetails,
    string? LogoUrl);

public sealed class CompanySettingsValidationException(string message) : Exception(message);

public sealed class CompanySettingsService(CrmDbContext db)
{
    public async Task<CompanySettingsView?> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await db.CompanySettings.AsNoTracking()
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return settings is null ? null : ToView(settings);
    }

    public async Task<CompanySettingsView> SaveAsync(
        Guid actorId,
        SaveCompanySettingsRequest request,
        CancellationToken cancellationToken)
    {
        var validated = Validate(request);
        var existing = await db.CompanySettings
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        JsonDocument? previous = existing is null ? null : Snapshot(existing);
        var action = existing is null ? "criado" : "atualizado";
        var entity = existing ?? new CompanySettings { LegalName = validated.LegalName };

        entity.LegalName = validated.LegalName;
        entity.TradeName = validated.TradeName;
        entity.TaxId = validated.TaxId;
        entity.StateRegistration = validated.StateRegistration;
        entity.Address = validated.Address;
        entity.Phone = validated.Phone;
        entity.ContactEmail = validated.ContactEmail;
        entity.InternationalBankDetails = validated.InternationalBankDetails;
        entity.LogoUrl = validated.LogoUrl;

        if (existing is null)
            db.CompanySettings.Add(entity);

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "configuracao_empresa",
            EntityId = entity.Id,
            Action = action,
            PreviousData = previous,
            NewData = Snapshot(entity)
        });

        await db.SaveChangesAsync(cancellationToken);
        return ToView(entity);
    }

    private static ValidatedCompanySettings Validate(SaveCompanySettingsRequest request)
    {
        var legalName = request.LegalName?.Trim();
        if (string.IsNullOrWhiteSpace(legalName) || legalName.Length > 200)
            throw new CompanySettingsValidationException("Razão social é obrigatória e deve ter até 200 caracteres.");

        var contactEmail = Optional(request.ContactEmail, 254, "E-mail de contato")?.ToLowerInvariant();
        if (contactEmail is not null)
        {
            try
            {
                if (!string.Equals(new MailAddress(contactEmail).Address, contactEmail, StringComparison.OrdinalIgnoreCase))
                    throw new FormatException();
            }
            catch (FormatException)
            {
                throw new CompanySettingsValidationException("E-mail de contato inválido.");
            }
        }

        var logoUrl = Optional(request.LogoUrl, 1000, "URL do logo");
        if (logoUrl is not null)
        {
            if (!Uri.TryCreate(logoUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                string.IsNullOrWhiteSpace(uri.Host))
                throw new CompanySettingsValidationException("URL do logo deve ser um endereço HTTP/HTTPS válido.");
            logoUrl = uri.ToString();
        }

        return new ValidatedCompanySettings(
            legalName,
            Optional(request.TradeName, 200, "Nome fantasia"),
            Optional(request.TaxId, 40, "CNPJ / Tax ID"),
            Optional(request.StateRegistration, 40, "Inscrição estadual"),
            Optional(request.Address, 500, "Endereço completo"),
            Optional(request.Phone, 40, "Telefone"),
            contactEmail,
            Optional(request.InternationalBankDetails, 1000, "Dados bancários internacionais"),
            logoUrl);
    }

    private static string? Optional(string? value, int maxLength, string label)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized?.Length > maxLength)
            throw new CompanySettingsValidationException($"{label} deve ter até {maxLength} caracteres.");
        return normalized;
    }

    private static JsonDocument Snapshot(CompanySettings settings) =>
        JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            settings.LegalName,
            settings.TradeName,
            settings.TaxId,
            settings.StateRegistration,
            settings.Address,
            settings.Phone,
            settings.ContactEmail,
            settings.InternationalBankDetails,
            settings.LogoUrl
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

    private static CompanySettingsView ToView(CompanySettings settings) => new(
        settings.Id,
        settings.LegalName,
        settings.TradeName,
        settings.TaxId,
        settings.StateRegistration,
        settings.Address,
        settings.Phone,
        settings.ContactEmail,
        settings.InternationalBankDetails,
        settings.LogoUrl);

    private sealed record ValidatedCompanySettings(
        string LegalName,
        string? TradeName,
        string? TaxId,
        string? StateRegistration,
        string? Address,
        string? Phone,
        string? ContactEmail,
        string? InternationalBankDetails,
        string? LogoUrl);
}
