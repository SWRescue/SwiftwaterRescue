using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Contracts;

namespace Swiftwater.Einsaetze.Infrastructure.Push;

/// <summary>Auftrag an den Push-Versand; der Anwendungsfall wartet nie auf Firebase.</summary>
/// <param name="Konten">Empfänger.</param>
/// <param name="Meldung">Inhalt.</param>
/// <param name="Still">Nur Daten ohne Anzeige an native Apps (stiller Test, ER-03).</param>
internal sealed record PushAuftrag(IReadOnlyCollection<Guid> Konten, MeldungDto Meldung, bool Still = false);

internal sealed class PushWarteschlange
{
    private readonly Channel<PushAuftrag> _kanal = Channel.CreateBounded<PushAuftrag>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest });

    public ChannelReader<PushAuftrag> Leser => _kanal.Reader;

    public void Einreihen(PushAuftrag auftrag) => _kanal.Writer.TryWrite(auftrag);
}

/// <summary>
/// Versendet Push-Nachrichten über Firebase Cloud Messaging (HTTP v1) an Web, Android und iOS (ADR 0019).
/// Ohne Dienstkonto ist der Versand aus. Tokens, die Firebase als ungültig meldet, werden gelöscht.
/// </summary>
internal sealed partial class FirebaseVersand(
    PushWarteschlange warteschlange,
    PushKonfiguration konfiguration,
    IHttpClientFactory httpFabrik,
    IServiceScopeFactory scopes,
    TimeProvider zeit,
    ILogger<FirebaseVersand> log) : BackgroundService
{
    public const string HttpClientName = "firebase";

    /// <summary>Art der Meldung, die beim Einsatzende den Alarm auf den Geräten zurücknimmt (PW-06).</summary>
    public const string Ruecknahme = "ruecknahme";
    private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";
    private const string StandardTokenUri = "https://oauth2.googleapis.com/token";

    private string? _zugriff;
    private DateTimeOffset _zugriffBis;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var auftrag in warteschlange.Leser.ReadAllAsync(stoppingToken))
        {
            try
            {
                await VersendenAsync(auftrag, stoppingToken);
            }
            catch (Exception fehler) when (fehler is not OperationCanceledException)
            {
                LogVersandFehler(log, fehler);
            }
        }
    }

    private async Task VersendenAsync(PushAuftrag auftrag, CancellationToken ct)
    {
        if (konfiguration.Dienstkonto is not { } konto)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var speicher = scope.ServiceProvider.GetRequiredService<IPushGeraeteSpeicher>();
        var geraete = (await speicher.VonKontenAsync(auftrag.Konten, ct)).Where(g => !auftrag.Still || g.Plattform != "Web").ToList();
        if (geraete.Count == 0)
        {
            return;
        }

        var zugriff = await ZugriffAsync(konto, ct);
        var http = httpFabrik.CreateClient(HttpClientName);
        var adresse = new Uri($"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(konto.ProjectId)}/messages:send");
        var ungueltig = 0;
        foreach (var geraet in geraete)
        {
            using var anfrage = new HttpRequestMessage(HttpMethod.Post, adresse)
            {
                Content = JsonContent.Create(auftrag.Still || (auftrag.Meldung.Art == Ruecknahme && geraet.Plattform == "Android") ? Datennachricht(geraet.Token, auftrag.Meldung) : Nachricht(geraet.Token, auftrag.Meldung)),
            };
            anfrage.Headers.Authorization = new("Bearer", zugriff);
            using var antwort = await http.SendAsync(anfrage, ct);
            if (antwort.IsSuccessStatusCode)
            {
                continue;
            }

            var text = await antwort.Content.ReadAsStringAsync(ct);
            if (antwort.StatusCode == HttpStatusCode.NotFound || text.Contains("UNREGISTERED", StringComparison.Ordinal)
                || (antwort.StatusCode == HttpStatusCode.BadRequest && text.Contains("registration token", StringComparison.OrdinalIgnoreCase)))
            {
                speicher.Entfernen(geraet);
                ungueltig++;
            }
            else
            {
                LogAntwort(log, (int)antwort.StatusCode, geraet.Plattform);
            }
        }

        if (ungueltig > 0)
        {
            await speicher.SpeichernAsync(ct);
            LogEntfernt(log, ungueltig);
        }
    }

    /// <summary>
    /// Benachrichtigung mit Daten. «Kritisch» verlangt auf Android hohe Priorität und im Browser eine Bestätigung;
    /// kritische Töne auf iOS (Durchbrechen von «Nicht stören») folgen mit der nativen App.
    /// </summary>
    internal static JsonObject Nachricht(string token, MeldungDto m)
    {
        var dringend = m.Stufe is "Kritisch" or "Hoch";
        // PW-06: Meldungen eines Einsatzes ersetzen sich gegenseitig (gleiche Kennung auf allen Systemen)
        var kennung = m.EinsatzId?.ToString() ?? m.Art;
        var daten = Daten(m);

        return new JsonObject
        {
            ["message"] = new JsonObject
            {
                ["token"] = token,
                ["notification"] = new JsonObject { ["title"] = m.Titel, ["body"] = m.Text },
                ["data"] = daten,
                ["android"] = new JsonObject
                {
                    ["priority"] = dringend ? "high" : "normal",
                    ["collapse_key"] = kennung,
                    ["notification"] = new JsonObject { ["tag"] = kennung },
                },
                ["apns"] = new JsonObject
                {
                    ["headers"] = new JsonObject { ["apns-priority"] = dringend ? "10" : "5", ["apns-collapse-id"] = kennung },
                    ["payload"] = new JsonObject { ["aps"] = m.Art == Ruecknahme ? new JsonObject() : new JsonObject { ["sound"] = "default" } },
                },
                ["webpush"] = new JsonObject
                {
                    ["headers"] = new JsonObject { ["Urgency"] = dringend ? "high" : "normal" },
                    ["notification"] = new JsonObject { ["requireInteraction"] = m.Stufe == "Kritisch", ["tag"] = kennung, ["renotify"] = false, ["silent"] = m.Art == Ruecknahme },
                },
            },
        };
    }

    /// <summary>
    /// Nur Daten, ohne Anzeige (stiller Test ER-03, Rücknahme auf Android PW-06): Hohe Priorität weckt die App
    /// auf Android, iOS erhält einen Hintergrund-Push (content-available).
    /// </summary>
    internal static JsonObject Datennachricht(string token, MeldungDto m) => new()
    {
        ["message"] = new JsonObject
        {
            ["token"] = token,
            ["data"] = Daten(m),
            ["android"] = new JsonObject { ["priority"] = "high" },
            ["apns"] = new JsonObject
            {
                ["headers"] = new JsonObject { ["apns-priority"] = "5", ["apns-push-type"] = "background" },
                ["payload"] = new JsonObject { ["aps"] = new JsonObject { ["content-available"] = 1 } },
            },
        },
    };

    private static JsonObject Daten(MeldungDto m)
    {
        var daten = new JsonObject
        {
            ["art"] = m.Art,
            ["mandant"] = m.Mandant,
            ["stufe"] = m.Stufe,
            ["titel"] = m.Titel,
            ["text"] = m.Text,
        };
        if (m.EinsatzId is { } id)
        {
            daten["einsatzId"] = id.ToString();
        }

        if (m.Farbe is not null)
        {
            daten["farbe"] = m.Farbe;
        }

        if (m.Ton is not null)
        {
            daten["ton"] = m.Ton;
        }

        return daten;
    }

    /// <summary>OAuth-Zugriff über ein selbst signiertes JWT des Dienstkontos (RS256), eine Stunde gültig.</summary>
    private async Task<string> ZugriffAsync(Dienstkonto konto, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        if (_zugriff is not null && jetzt < _zugriffBis)
        {
            return _zugriff;
        }

        var tokenUri = konto.TokenUri ?? StandardTokenUri;
        var kopf = Base64Url("""{"alg":"RS256","typ":"JWT"}"""u8.ToArray());
        var inhalt = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = konto.ClientEmail,
            ["scope"] = Scope,
            ["aud"] = tokenUri,
            ["iat"] = jetzt.ToUnixTimeSeconds(),
            ["exp"] = jetzt.AddHours(1).ToUnixTimeSeconds(),
        }));
        using var rsa = RSA.Create();
        rsa.ImportFromPem(konto.PrivateKey);
        var signatur = Base64Url(rsa.SignData(Encoding.ASCII.GetBytes($"{kopf}.{inhalt}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        var http = httpFabrik.CreateClient(HttpClientName);
        using var antwort = await http.PostAsync(new Uri(tokenUri), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["assertion"] = $"{kopf}.{inhalt}.{signatur}",
        }), ct);
        antwort.EnsureSuccessStatusCode();
        var json = await antwort.Content.ReadFromJsonAsync<JsonObject>(ct);
        _zugriff = json?["access_token"]?.GetValue<string>() ?? throw new InvalidOperationException("Firebase lieferte kein Zugriffstoken.");
        _zugriffBis = jetzt.AddMinutes(50);
        return _zugriff;
    }

    private static string Base64Url(byte[] daten) => Convert.ToBase64String(daten).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [LoggerMessage(Level = LogLevel.Warning, Message = "Push-Versand über Firebase fehlgeschlagen.")]
    private static partial void LogVersandFehler(ILogger logger, Exception fehler);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Firebase antwortete mit Status {Status} ({Plattform}).")]
    private static partial void LogAntwort(ILogger logger, int status, string plattform);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Anzahl} ungültige Push-Tokens entfernt.")]
    private static partial void LogEntfernt(ILogger logger, int anzahl);
}
