using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Contracts;

namespace Swiftwater.Einsaetze.Infrastructure.Push;

/// <summary>
/// Abschnitt <c>Push:Firebase</c>. Das Dienstkonto ist geheim und liegt nie im Repository (Datei ausserhalb,
/// Umgebungsvariable oder Key Vault); die Web-Konfiguration und der VAPID-Schlüssel sind öffentlich.
/// </summary>
public sealed class FirebaseEinstellungen
{
    public const string Abschnitt = "Push:Firebase";

    /// <summary>Pfad zur JSON-Datei des Dienstkontos.</summary>
    public string? DienstkontoDatei { get; set; }

    /// <summary>Inhalt des Dienstkontos als JSON (z. B. aus Key Vault); Vorrang vor der Datei.</summary>
    public string? DienstkontoJson { get; set; }

    /// <summary>Öffentliche Firebase-Konfiguration für den Browser (apiKey, projectId, messagingSenderId, appId …).</summary>
    public Dictionary<string, string> Web { get; set; } = [];

    /// <summary>Öffentlicher VAPID-Schlüssel für Web-Push.</summary>
    public string? VapidSchluessel { get; set; }
}

/// <summary>Felder des Dienstkontos, die der Versand braucht.</summary>
internal sealed record Dienstkonto(
    [property: JsonPropertyName("project_id")] string ProjectId,
    [property: JsonPropertyName("client_email")] string ClientEmail,
    [property: JsonPropertyName("private_key")] string PrivateKey,
    [property: JsonPropertyName("token_uri")] string? TokenUri);

internal sealed class PushKonfiguration(IOptions<FirebaseEinstellungen> optionen) : IPushKonfiguration
{
    private readonly Lazy<Dienstkonto?> _dienstkonto = new(() => Laden(optionen.Value));

    public Dienstkonto? Dienstkonto => _dienstkonto.Value;

    public PushKonfigurationDto Oeffentlich() => Dienstkonto is null
        ? new PushKonfigurationDto(false, new Dictionary<string, string>(), null)
        : new PushKonfigurationDto(true, optionen.Value.Web, optionen.Value.VapidSchluessel);

    private static Dienstkonto? Laden(FirebaseEinstellungen e)
    {
        var json = !string.IsNullOrWhiteSpace(e.DienstkontoJson) ? e.DienstkontoJson
            : !string.IsNullOrWhiteSpace(e.DienstkontoDatei) && File.Exists(e.DienstkontoDatei) ? File.ReadAllText(e.DienstkontoDatei)
            : null;
        if (json is null)
        {
            return null;
        }

        var konto = JsonSerializer.Deserialize<Dienstkonto>(json);
        return konto is { ProjectId.Length: > 0, ClientEmail.Length: > 0, PrivateKey.Length: > 0 } ? konto : null;
    }
}
