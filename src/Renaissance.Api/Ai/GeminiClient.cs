using System.Net.Http.Json;
using System.Text.Json;

namespace Renaissance.Api.Ai;

public interface IGeminiClient
{
    bool IsConfigured { get; }
    string Model { get; }
    Task<string> GenerateTextAsync(string systemInstruction, string userPrompt, CancellationToken cancellationToken);
}

public sealed class GeminiNotConfiguredException(string message) : Exception(message);

public sealed class GeminiRequestException(string message) : Exception(message);

public sealed class GeminiHttpClient(IHttpClientFactory httpClientFactory, IConfiguration configuration) : IGeminiClient
{
    private string ApiKey => (configuration["Gemini:ApiKey"] ?? string.Empty).Trim();
    public string Model => string.IsNullOrWhiteSpace(configuration["Gemini:Model"])
        ? "gemini-2.5-flash"
        : configuration["Gemini:Model"]!.Trim();

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    public async Task<string> GenerateTextAsync(
        string systemInstruction,
        string userPrompt,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            throw new GeminiNotConfiguredException("Integração de IA não configurada. Defina a variável Gemini__ApiKey no Railway.");

        var client = httpClientFactory.CreateClient("GeminiApi");
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(Model)}:generateContent?key={Uri.EscapeDataString(ApiKey)}";

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemInstruction } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userPrompt } }
                }
            },
            generationConfig = new
            {
                temperature = 0.35,
                maxOutputTokens = 1024
            }
        };

        using var response = await client.PostAsJsonAsync(url, payload, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new GeminiRequestException($"Erro ao consultar Gemini ({(int)response.StatusCode}). Verifique a chave Gemini__ApiKey.");
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var text = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            return string.IsNullOrWhiteSpace(text)
                ? throw new GeminiRequestException("A IA retornou uma resposta vazia.")
                : text.Trim();
        }
        catch (GeminiRequestException)
        {
            throw;
        }
        catch
        {
            throw new GeminiRequestException("Não foi possível interpretar a resposta retornada pela API Gemini.");
        }
    }
}
