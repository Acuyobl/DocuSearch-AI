using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocuSearch.Models;
using Microsoft.Extensions.Options;

namespace DocuSearch.Services;

public sealed class DeepSeekOptions
{
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "https://api.deepseek.com";
    /// <summary>Clave de la API de pago. Solo por entorno o secretos (DeepSeek__ApiKey), nunca en el repositorio.</summary>
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "deepseek-chat";
    public int TimeoutSeconds { get; set; } = 120;
    public int MaxOutputTokens { get; set; } = 2048;
    /// <summary>Precio en USD por millón de tokens, para el presupuesto de IA (0 = usa el precio por defecto de AiGovernance).</summary>
    public decimal InputCostPerMillion { get; set; }
    public decimal OutputCostPerMillion { get; set; }
}

/// <summary>
/// Motor generativo directo contra la API de pago de DeepSeek (compatible con OpenAI), sin OpenCode.
/// Envía solo la pregunta y las fuentes autorizadas, exige JSON {answer, citations} y valida las
/// citas en C# igual que el resto de motores; AG-02 sigue siendo la puerta final.
/// </summary>
public sealed class DeepSeekClient
{
    private readonly HttpClient http;
    private readonly DeepSeekOptions settings;
    private readonly AgentResilience resilience;

    public DeepSeekClient(HttpClient http, IOptions<DeepSeekOptions> options, AgentResilience? resilience = null)
    {
        settings = options.Value;
        this.http = http;
        this.resilience = resilience ?? new AgentResilience(Options.Create(new ResilienceOptions()),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AgentResilience>.Instance);
        if (Uri.TryCreate(settings.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var endpoint) && endpoint.Scheme == "https")
            http.BaseAddress ??= endpoint;
        http.Timeout = TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 5, 600) + 10);
    }

    /// <summary>Activo si está habilitado, tiene clave y la URL es HTTPS.</summary>
    public bool Enabled => settings.Enabled && !string.IsNullOrWhiteSpace(settings.ApiKey) && http.BaseAddress is not null;
    public string Model => settings.Model;
    public decimal InputCostPerMillion => settings.InputCostPerMillion;
    public decimal OutputCostPerMillion => settings.OutputCostPerMillion;

    /// <summary>Comprueba la clave contra GET /models (no consume tokens).</summary>
    public async Task CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!Enabled) throw new InvalidOperationException("DeepSeek está desactivado o no tiene clave (DeepSeek__ApiKey).");
        using var request = new HttpRequestMessage(HttpMethod.Get, "models");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(Describe(response.StatusCode));
    }

    public Task<AgentAnswer> GenerateAsync(string query, IReadOnlyList<SearchHit> sources, AnswerStyle style = AnswerStyle.Default) =>
        resilience.ExecuteAsync("deepseek.generate",
            cancellationToken => GenerateOnceAsync(query, sources, style, cancellationToken));

    private async Task<AgentAnswer> GenerateOnceAsync(string query, IReadOnlyList<SearchHit> sources, AnswerStyle style,
        CancellationToken cancellationToken)
    {
        if (!Enabled) throw new InvalidOperationException("DeepSeek está desactivado o no tiene clave (DeepSeek__ApiKey).");
        if (string.IsNullOrWhiteSpace(query) || query.Length > 2000)
            throw new InvalidOperationException("La consulta debe tener entre 1 y 2000 caracteres.");
        if (sources.Count == 0) throw new InvalidOperationException("No hay fuentes autorizadas para consultar al modelo.");

        var selected = sources.DistinctBy(source => (source.Document.Id, source.PageNumber))
            .Take(6).ToList();
        var payload = JsonSerializer.Serialize(new
        {
            question = query,
            sources = selected.Select((source, index) => new
            {
                id = index + 1,
                code = source.Document.InternalCode,
                title = source.Document.Title,
                page = source.PageNumber,
                text = TextAnalysis.Truncate(source.Snippet, 1500)
            })
        }, Catalog.Json);

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(new
            {
                model = settings.Model,
                messages = new object[]
                {
                    new { role = "system", content = AssistantPrompt.For(style) },
                    new { role = "user", content = payload }
                },
                response_format = new { type = "json_object" },
                temperature = 0.2,
                max_tokens = Math.Clamp(settings.MaxOutputTokens, 256, 8192),
                stream = false
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(Describe(response.StatusCode));

        var completion = await response.Content.ReadFromJsonAsync<Completion>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("DeepSeek devolvió una respuesta vacía.");
        var text = completion.Choices?.FirstOrDefault()?.Message?.Content;
        return Parse(text, selected, settings.Model, completion.Usage?.PromptTokens, completion.Usage?.CompletionTokens);
    }

    /// <summary>Valida el JSON {answer, citations} y traduce las citas a las fuentes enviadas.</summary>
    public static AgentAnswer Parse(string? text, IReadOnlyList<SearchHit> selected, string model, long? inputTokens, long? outputTokens)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("DeepSeek devolvió una respuesta vacía.");
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
            throw new InvalidOperationException("DeepSeek devolvió una respuesta sin el formato de citas requerido. No se ha mostrado como válida.");
        Generated? generated;
        try
        {
            generated = JsonSerializer.Deserialize<Generated>(text[start..(end + 1)], Catalog.Json);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("DeepSeek devolvió una respuesta sin el formato de citas requerido. No se ha mostrado como válida.", ex);
        }
        if (string.IsNullOrWhiteSpace(generated?.Answer) || generated.Answer.Length > AgentVerifier.MaxAnswerLength ||
            !AgentVerifier.TryNormalizeCitations(AgentVerifier.CitationsOrInline(generated.Citations, generated.Answer),
                selected.Count, out var citations, out _))
            throw new InvalidOperationException(
                "DeepSeek devolvió contenido vacío o citas fuera de las fuentes autorizadas. La respuesta se ha bloqueado. " +
                $"(respuesta: {generated?.Answer?.Length ?? 0} caracteres; citas: [{string.Join(",", generated?.Citations ?? [])}]; fuentes: {selected.Count})");
        if (inputTokens < 0 || outputTokens < 0)
            throw new InvalidOperationException("DeepSeek devolvió contadores de tokens inválidos.");
        return new AgentAnswer(generated.Answer.Trim(), citations.Select(id => selected[id - 1]).ToList(),
            $"DeepSeek API · {model}", inputTokens, outputTokens);
    }

    private static string Describe(System.Net.HttpStatusCode status) => (int)status switch
    {
        401 => "DeepSeek rechazó la clave de API (401). Revisa DeepSeek__ApiKey.",
        402 => "La cuenta de DeepSeek no tiene saldo (402).",
        429 => "DeepSeek limitó las peticiones (429). Inténtalo de nuevo en unos segundos.",
        >= 500 => $"DeepSeek no está disponible ({(int)status}).",
        _ => $"DeepSeek respondió HTTP {(int)status}."
    };

    private sealed record Generated(string? Answer, int[]? Citations);
    private sealed record Completion(List<Choice>? Choices, CompletionUsage? Usage);
    private sealed record Choice(ChoiceMessage? Message);
    private sealed record ChoiceMessage(string? Content);
    private sealed record CompletionUsage(
        [property: JsonPropertyName("prompt_tokens")] long? PromptTokens,
        [property: JsonPropertyName("completion_tokens")] long? CompletionTokens);
}
