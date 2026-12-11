using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Swiftwater.Foederation.Application;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Foederation.Domain;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Infrastructure;

/// <summary>Einstellungen der Föderation in der Konfiguration (Abschnitt «Foederation»).</summary>
public sealed class FoederationKonfiguration
{
    public const string Abschnitt = "Foederation";

    /// <summary>Basisadresse dieser Instanz, wie Partner sie aufrufen (z. B. <c>https://swiftwater.example.ch</c>).</summary>
    public string EigeneAdresse { get; set; } = string.Empty;

    /// <summary>Erlaubt Partner im internen Netz (nur Entwicklung und eigene Netze).</summary>
    public bool InterneAdressenErlaubt { get; set; }

    /// <summary>Wartezeit je Anfrage an einen Partner in Sekunden.</summary>
    public int WartezeitS { get; set; } = 6;
}

internal sealed class EigeneInstanz(IOptions<FoederationKonfiguration> optionen) : IEigeneInstanz
{
    private static readonly string Fassung =
        (Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev").Split('+')[0];

    public string Adresse => optionen.Value.EigeneAdresse.Trim().TrimEnd('/');

    public string Version => Fassung;
}

/// <summary>
/// Sendet Anfragen an Partner (ADR 0006): extern über HTTP an <c>{Adresse}/fed/v1/{Kennung}/{Route}</c> mit Signatur,
/// intern im Prozess im Mandanten des Partners über dieselbe Prüfung der Vereinbarung.
/// </summary>
internal sealed class PartnerKanal(
    IHttpClientFactory http,
    IGeheimnisschutz geheimnis,
    IMandantKatalog katalog,
    IMandantKontext mandant,
    IServiceScopeFactory scopes,
    IOptions<FoederationKonfiguration> optionen,
    TimeProvider zeit) : IPartnerKanal
{
    public const string HttpClientName = "foederation";

    /// <summary>Höchste Grösse einer Antwort.</summary>
    private const int AntwortMax = 2 * 1024 * 1024;

    public Task<Partnerantwort> SendenAsync(Partner partner, string route, JsonNode? daten, CancellationToken ct) =>
        partner.Art == Partnerart.Intern ? InternAsync(partner, route, daten, ct) : ExternAsync(partner, route, daten, ct);

    private async Task<Partnerantwort> ExternAsync(Partner partner, string route, JsonNode? daten, CancellationToken ct)
    {
        if (partner.Schluessel is null || !Partner.AdresseGueltig(partner.Adresse))
        {
            return Partnerantwort.Fehler("foederation.nicht_bereit");
        }

        var uhr = Stopwatch.StartNew();
        try
        {
            var schluessel = geheimnis.Lesen(partner.Schluessel);
            if (schluessel is null)
            {
                return Partnerantwort.Fehler("foederation.nicht_bereit");
            }

            var inhalt = daten?.ToJsonString() ?? string.Empty;
            var ts = zeit.GetUtcNow().ToUnixTimeSeconds();
            var einmalwert = Signatur.NeuerEinmalwert();
            using var anfrage = new HttpRequestMessage(HttpMethod.Post, $"{partner.Adresse}/fed/v1/{partner.Kennung}/{route}")
            {
                Content = new StringContent(inhalt, Encoding.UTF8, "application/json"),
            };
            anfrage.Headers.Add(Signatur.KopfKid, partner.Kid);
            anfrage.Headers.Add(Signatur.KopfZeit, ts.ToString(System.Globalization.CultureInfo.InvariantCulture));
            anfrage.Headers.Add(Signatur.KopfEinmalwert, einmalwert);
            anfrage.Headers.Add(Signatur.KopfSignatur, Signatur.Berechnen(schluessel, ts, einmalwert, route, inhalt));

            using var frist = CancellationTokenSource.CreateLinkedTokenSource(ct);
            frist.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(optionen.Value.WartezeitS, 1, 60)));
            using var antwort = await http.CreateClient(HttpClientName).SendAsync(anfrage, HttpCompletionOption.ResponseHeadersRead, frist.Token);
            if (antwort.Content.Headers.ContentLength > AntwortMax)
            {
                return Partnerantwort.Fehler("foederation.antwort", uhr.ElapsedMilliseconds);
            }

            var text = await antwort.Content.ReadAsStringAsync(frist.Token);
            if (text.Length > AntwortMax)
            {
                return Partnerantwort.Fehler("foederation.antwort", uhr.ElapsedMilliseconds);
            }

            if (!antwort.IsSuccessStatusCode)
            {
                return Partnerantwort.Fehler(Code(antwort.StatusCode, text), uhr.ElapsedMilliseconds);
            }

            var knoten = string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
            return new Partnerantwort(true, knoten, null, uhr.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Partnerantwort.Fehler("foederation.zeitueberschreitung", uhr.ElapsedMilliseconds);
        }
        catch (JsonException)
        {
            return Partnerantwort.Fehler("foederation.antwort", uhr.ElapsedMilliseconds);
        }
        catch (HttpRequestException)
        {
            return Partnerantwort.Fehler("foederation.nicht_erreichbar", uhr.ElapsedMilliseconds);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return Partnerantwort.Fehler("foederation.nicht_bereit", uhr.ElapsedMilliseconds);
        }
    }

    private async Task<Partnerantwort> InternAsync(Partner partner, string route, JsonNode? daten, CancellationToken ct)
    {
        var uhr = Stopwatch.StartNew();
        var ziel = await katalog.NachKennungAsync(partner.Kennung, ct);
        var eigene = await katalog.NachIdAsync(mandant.MandantId, ct);
        if (ziel is not { Aktiv: true } || eigene is null)
        {
            return Partnerantwort.Fehler("foederation.nicht_gefunden", uhr.ElapsedMilliseconds);
        }

        // Eigener Bereich mit dem Mandanten des Partners; die Daten werden kopiert, nie geteilt
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IMandantKontextSetzen>().Setzen(ziel.Id, ziel.Verbindungsname);
        var empfang = scope.ServiceProvider.GetRequiredService<FoederationEmpfang>();
        var kopie = daten is null ? null : JsonNode.Parse(daten.ToJsonString());
        var r = await empfang.InternAsync(eigene.Kennung, route, kopie, ct);
        return r.IstErfolg
            ? new Partnerantwort(true, r.Wert is null ? null : JsonNode.Parse(r.Wert.ToJsonString()), null, uhr.ElapsedMilliseconds)
            : Partnerantwort.Fehler(r.Fehler!.Code, uhr.ElapsedMilliseconds);
    }

    /// <summary>Code aus der Problemantwort des Partners, sonst aus dem Status.</summary>
    private static string Code(HttpStatusCode status, string text)
    {
        try
        {
            if (JsonNode.Parse(text)?["code"] is JsonValue v && v.TryGetValue<string>(out var c) && c.Length <= 80 && c.StartsWith("foederation.", StringComparison.Ordinal))
            {
                return c;
            }
        }
        catch (JsonException)
        {
            // kein JSON
        }

        return status switch
        {
            HttpStatusCode.Unauthorized => "foederation.abgelehnt",
            HttpStatusCode.Forbidden => "foederation.keine_vereinbarung",
            HttpStatusCode.NotFound => "foederation.nicht_gefunden",
            _ => "foederation.fehler",
        };
    }
}
