using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Swiftwater.Assistent.Application;
using Swiftwater.Assistent.Domain;

namespace Swiftwater.Assistent.Infrastructure;

/// <summary>Konfiguration des Moduls (Abschnitt «Assistent»).</summary>
public sealed class AssistentKonfiguration
{
    public const string Abschnitt = "Assistent";

    /// <summary>Erlaubt Anbieter im internen Netz (z. B. Ollama auf dem eigenen Server).</summary>
    public bool InterneAdressenErlaubt { get; set; }
}

/// <summary>
/// Ruft das Sprachmodell auf (AI-01): OpenAI-kompatibel (<c>/chat/completions</c>, auch Mistral, Ollama, LM Studio)
/// oder die Messages-API von Anthropic (<c>/v1/messages</c>). Inhalte werden nie geloggt.
/// </summary>
internal sealed partial class Sprachmodell(IHttpClientFactory fabrik, ILogger<Sprachmodell> log) : ISprachmodell
{
    public const string HttpClientName = "assistent";

    public async Task<Sprachantwort> FragenAsync(Sprachzugang zugang, string system, IReadOnlyList<Sprachnachricht> nachrichten, CancellationToken ct)
    {
        using var frist = CancellationTokenSource.CreateLinkedTokenSource(ct);
        frist.CancelAfter(TimeSpan.FromSeconds(zugang.WartezeitS));
        try
        {
            using var anfrage = zugang.Anbieter == Assistenteinstellungen.Anthropic ? Anthropic(zugang, system, nachrichten) : OpenAi(zugang, system, nachrichten);
            using var antwort = await fabrik.CreateClient(HttpClientName).SendAsync(anfrage, frist.Token);
            if (!antwort.IsSuccessStatusCode)
            {
                LogFehler(log, ((int)antwort.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture));
                return Sprachantwort.Fehler(antwort.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "assistent.anmeldung",
                    HttpStatusCode.TooManyRequests => "assistent.ueberlastet",
                    HttpStatusCode.NotFound => "assistent.modell_unbekannt",
                    _ => "assistent.fehler",
                });
            }

            var json = await antwort.Content.ReadFromJsonAsync<JsonObject>(frist.Token);
            return json is null ? Sprachantwort.Fehler("assistent.fehler")
                : zugang.Anbieter == Assistenteinstellungen.Anthropic ? LesenAnthropic(json) : LesenOpenAi(json);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            LogFehler(log, "Zeitüberschreitung");
            return Sprachantwort.Fehler("assistent.zeit");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException or InvalidOperationException)
        {
            LogFehler(log, ex.GetType().Name);
            return Sprachantwort.Fehler("assistent.verbindung");
        }
    }

    private static HttpRequestMessage OpenAi(Sprachzugang z, string system, IReadOnlyList<Sprachnachricht> nachrichten)
    {
        var liste = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = system } };
        foreach (var n in nachrichten)
        {
            liste.Add(new JsonObject { ["role"] = n.Rolle, ["content"] = n.Text });
        }

        var body = new JsonObject { ["model"] = z.Modell, ["max_tokens"] = z.MaxTokens, ["messages"] = liste };
        var anfrage = new HttpRequestMessage(HttpMethod.Post, z.Url + "/chat/completions") { Content = JsonContent.Create(body) };
        if (!string.IsNullOrEmpty(z.Schluessel))
        {
            anfrage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", z.Schluessel);
        }

        return anfrage;
    }

    private static HttpRequestMessage Anthropic(Sprachzugang z, string system, IReadOnlyList<Sprachnachricht> nachrichten)
    {
        var liste = new JsonArray();
        foreach (var n in nachrichten)
        {
            liste.Add(new JsonObject { ["role"] = n.Rolle, ["content"] = n.Text });
        }

        var body = new JsonObject { ["model"] = z.Modell, ["max_tokens"] = z.MaxTokens, ["system"] = system, ["messages"] = liste };
        var anfrage = new HttpRequestMessage(HttpMethod.Post, z.Url + "/v1/messages") { Content = JsonContent.Create(body) };
        anfrage.Headers.Add("x-api-key", z.Schluessel ?? string.Empty);
        anfrage.Headers.Add("anthropic-version", "2023-06-01");
        return anfrage;
    }

    internal static Sprachantwort LesenOpenAi(JsonObject json)
    {
        var text = json["choices"]?[0]?["message"]?["content"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return Sprachantwort.Fehler("assistent.leer");
        }

        return new(true, text, null, Zahl(json["usage"]?["prompt_tokens"]), Zahl(json["usage"]?["completion_tokens"]));
    }

    internal static Sprachantwort LesenAnthropic(JsonObject json)
    {
        if (json["stop_reason"]?.GetValue<string>() == "refusal")
        {
            return Sprachantwort.Fehler("assistent.abgelehnt");
        }

        var text = string.Concat((json["content"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Where(b => b["type"]?.GetValue<string>() == "text")
            .Select(b => b["text"]?.GetValue<string>() ?? string.Empty));
        if (string.IsNullOrWhiteSpace(text))
        {
            return Sprachantwort.Fehler("assistent.leer");
        }

        return new(true, text, null, Zahl(json["usage"]?["input_tokens"]), Zahl(json["usage"]?["output_tokens"]));
    }

    private static int Zahl(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Anfrage an den AI-Anbieter fehlgeschlagen ({Grund})")]
    private static partial void LogFehler(ILogger logger, string grund);
}
