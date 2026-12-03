using System.Net.Http.Json;
using System.Text.Json;

namespace Renaissance.Api.WhatsApp;

public sealed record WhatsAppConnectionStatus(
    bool Configured,
    string State,
    string InstanceName,
    string? Error = null);

public sealed record WhatsAppConnectResult(
    string State,
    string? QrCodeBase64,
    string? PairingCode,
    string Message);

public sealed record WhatsAppDeliveryResult(
    bool Succeeded,
    string Message);

public interface IWhatsAppGateway
{
    bool IsConfigured { get; }
    string InstanceName { get; }
    Task<WhatsAppConnectionStatus> GetConnectionStatusAsync(CancellationToken cancellationToken);
    Task<WhatsAppConnectResult> ConnectAndGetQrCodeAsync(CancellationToken cancellationToken);
    Task<WhatsAppDeliveryResult> DisconnectAsync(CancellationToken cancellationToken);
    Task<WhatsAppDeliveryResult> SendTextAsync(string phoneDigits, string text, CancellationToken cancellationToken);
    Task<WhatsAppDeliveryResult> SendPdfDocumentAsync(string phoneDigits, byte[] pdfBytes, string fileName, string caption, CancellationToken cancellationToken);
}

public sealed class EvolutionWhatsAppClient(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<EvolutionWhatsAppClient> logger) : IWhatsAppGateway
{
    private readonly string _baseUrl = (configuration["WhatsApp:BaseUrl"] ?? string.Empty).Trim().TrimEnd('/');
    private readonly string _apiKey = (configuration["WhatsApp:ApiKey"] ?? string.Empty).Trim();
    private readonly string _instanceName = string.IsNullOrWhiteSpace(configuration["WhatsApp:InstanceName"])
        ? "renaissance-crm"
        : configuration["WhatsApp:InstanceName"]!.Trim();

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_baseUrl) && !string.IsNullOrWhiteSpace(_apiKey);
    public string InstanceName => _instanceName;

    private HttpClient CreateClient()
    {
        var client = httpClientFactory.CreateClient("EvolutionApi");
        client.BaseAddress = new Uri(_baseUrl + "/");
        client.Timeout = TimeSpan.FromSeconds(25);
        client.DefaultRequestHeaders.Remove("apikey");
        client.DefaultRequestHeaders.Add("apikey", _apiKey);
        return client;
    }

    public async Task<WhatsAppConnectionStatus> GetConnectionStatusAsync(CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            return new WhatsAppConnectionStatus(false, "unconfigured", _instanceName, "Serviço Evolution API não configurado nas variáveis de ambiente.");

        try
        {
            using var client = CreateClient();
            using var response = await client.GetAsync($"instance/connectionState/{Uri.EscapeDataString(_instanceName)}", cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return new WhatsAppConnectionStatus(true, "not_created", _instanceName);

            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new WhatsAppConnectionStatus(true, "disconnected", _instanceName, $"Evolution API retornou {(int)response.StatusCode}.");

            var state = ExtractState(raw) ?? "disconnected";
            return new WhatsAppConnectionStatus(true, state, _instanceName);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to query Evolution API connection state.");
            return new WhatsAppConnectionStatus(true, "unreachable", _instanceName, "Serviço WhatsApp iniciando ou temporariamente indisponível.");
        }
    }

    public async Task<WhatsAppConnectResult> ConnectAndGetQrCodeAsync(CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            return new WhatsAppConnectResult("unconfigured", null, null, "Serviço Evolution API não configurado.");

        try
        {
            var current = await GetConnectionStatusAsync(cancellationToken);
            if (string.Equals(current.State, "open", StringComparison.OrdinalIgnoreCase))
                return new WhatsAppConnectResult("open", null, null, "WhatsApp já está conectado!");

            using var client = CreateClient();
            if (current.State == "not_created")
            {
                using var createRes = await client.PostAsJsonAsync("instance/create", new
                {
                    instanceName = _instanceName,
                    integration = "WHATSAPP-BAILEYS",
                    qrcode = true
                }, cancellationToken);
                var createBody = await createRes.Content.ReadAsStringAsync(cancellationToken);
                if (createRes.IsSuccessStatusCode)
                {
                    var qr = ExtractQrBase64(createBody);
                    var pairing = ExtractPairingCode(createBody);
                    if (!string.IsNullOrWhiteSpace(qr))
                        return new WhatsAppConnectResult("connecting", NormalizeDataUri(qr), pairing, "Escaneie o QR Code no seu WhatsApp (Aparelhos conectados).");
                }
            }

            using var connectRes = await client.GetAsync($"instance/connect/{Uri.EscapeDataString(_instanceName)}", cancellationToken);
            var connectBody = await connectRes.Content.ReadAsStringAsync(cancellationToken);
            if (!connectRes.IsSuccessStatusCode)
                return new WhatsAppConnectResult("error", null, null, $"Não foi possível gerar o QR Code (HTTP {(int)connectRes.StatusCode}).");

            var state = ExtractState(connectBody);
            if (string.Equals(state, "open", StringComparison.OrdinalIgnoreCase))
                return new WhatsAppConnectResult("open", null, null, "WhatsApp conectado!");

            var qrBase64 = ExtractQrBase64(connectBody);
            var pairingCode = ExtractPairingCode(connectBody);
            if (!string.IsNullOrWhiteSpace(qrBase64))
                return new WhatsAppConnectResult("connecting", NormalizeDataUri(qrBase64), pairingCode, "Escaneie o QR Code no seu WhatsApp (Configurações → Aparelhos conectados).");

            return new WhatsAppConnectResult("connecting", null, pairingCode, "Aguardando QR Code da Evolution API. Clique em atualizar em alguns segundos.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to connect Evolution API instance.");
            return new WhatsAppConnectResult("unreachable", null, null, "Não foi possível comunicar com o serviço WhatsApp agora. Tente novamente em instantes.");
        }
    }

    public async Task<WhatsAppDeliveryResult> DisconnectAsync(CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            return new WhatsAppDeliveryResult(false, "Serviço Evolution API não configurado.");

        try
        {
            using var client = CreateClient();
            using var response = await client.DeleteAsync($"instance/logout/{Uri.EscapeDataString(_instanceName)}", cancellationToken);
            return response.IsSuccessStatusCode
                ? new WhatsAppDeliveryResult(true, "WhatsApp desconectado.")
                : new WhatsAppDeliveryResult(false, $"Falha ao desconectar (HTTP {(int)response.StatusCode}).");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to disconnect Evolution API instance.");
            return new WhatsAppDeliveryResult(false, "Erro de comunicação ao desconectar WhatsApp.");
        }
    }

    public async Task<WhatsAppDeliveryResult> SendTextAsync(string phoneDigits, string text, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            return new WhatsAppDeliveryResult(false, "Evolution API não configurada.");

        try
        {
            using var client = CreateClient();
            using var response = await client.PostAsJsonAsync(
                $"message/sendText/{Uri.EscapeDataString(_instanceName)}",
                new { number = phoneDigits, text },
                cancellationToken);
            if (response.IsSuccessStatusCode)
                return new WhatsAppDeliveryResult(true, "Mensagem enviada no WhatsApp.");

            var errBody = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogWarning("Evolution sendText failed with {Status}: {Body}", (int)response.StatusCode, Truncate(errBody, 300));
            return new WhatsAppDeliveryResult(false, $"Falha ao enviar texto (HTTP {(int)response.StatusCode}). Verifique se o WhatsApp está conectado.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Evolution sendText error.");
            return new WhatsAppDeliveryResult(false, "Erro de rede ao enviar mensagem no WhatsApp.");
        }
    }

    public async Task<WhatsAppDeliveryResult> SendPdfDocumentAsync(
        string phoneDigits,
        byte[] pdfBytes,
        string fileName,
        string caption,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            return new WhatsAppDeliveryResult(false, "Evolution API não configurada.");

        try
        {
            using var client = CreateClient();
            using var response = await client.PostAsJsonAsync(
                $"message/sendMedia/{Uri.EscapeDataString(_instanceName)}",
                new
                {
                    number = phoneDigits,
                    mediatype = "document",
                    mimetype = "application/pdf",
                    caption,
                    media = Convert.ToBase64String(pdfBytes),
                    fileName
                },
                cancellationToken);
            if (response.IsSuccessStatusCode)
                return new WhatsAppDeliveryResult(true, "PDF enviado no WhatsApp.");

            var errBody = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogWarning("Evolution sendMedia failed with {Status}: {Body}", (int)response.StatusCode, Truncate(errBody, 300));
            return new WhatsAppDeliveryResult(false, $"Falha ao enviar PDF (HTTP {(int)response.StatusCode}). Verifique se o WhatsApp está conectado.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Evolution sendMedia error.");
            return new WhatsAppDeliveryResult(false, "Erro de rede ao enviar PDF no WhatsApp.");
        }
    }

    private static string? ExtractState(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("instance", out var inst) && inst.TryGetProperty("state", out var st) && st.ValueKind == JsonValueKind.String)
                return st.GetString();
            if (root.TryGetProperty("state", out var direct) && direct.ValueKind == JsonValueKind.String)
                return direct.GetString();
        }
        catch { }
        return null;
    }

    private static string? ExtractQrBase64(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("qrcode", out var qrObj) && qrObj.ValueKind == JsonValueKind.Object &&
                qrObj.TryGetProperty("base64", out var qrB64) && qrB64.ValueKind == JsonValueKind.String)
                return qrB64.GetString();
            if (root.TryGetProperty("base64", out var direct) && direct.ValueKind == JsonValueKind.String)
                return direct.GetString();
        }
        catch { }
        return null;
    }

    private static string? ExtractPairingCode(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("pairingCode", out var code) && code.ValueKind == JsonValueKind.String)
                return code.GetString();
            if (root.TryGetProperty("qrcode", out var qrObj) && qrObj.ValueKind == JsonValueKind.Object &&
                qrObj.TryGetProperty("pairingCode", out var nested) && nested.ValueKind == JsonValueKind.String)
                return nested.GetString();
        }
        catch { }
        return null;
    }

    private static string NormalizeDataUri(string raw) =>
        raw.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)
            ? raw
            : $"data:image/png;base64,{raw}";

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
