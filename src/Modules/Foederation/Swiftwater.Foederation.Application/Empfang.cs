using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Foederation.Domain;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Application;

/// <summary>
/// Nimmt Anfragen von Partnern an (PO-02, PO-13): extern mit Signatur, Zeitfenster und Einmalwert, intern über die
/// Vereinbarung mit dem anfragenden Mandanten. Beide Wege führen über dieselbe Prüfung der Vereinbarung (ADR 0006).
/// </summary>
public sealed class FoederationEmpfang(
    IFoederationSpeicher speicher,
    IGeheimnisschutz geheimnis,
    IEnumerable<IPartnerroute> routen,
    TimeProvider zeit)
{
    /// <summary>Gleiche Antwort für unbekannten Schlüssel, falsche Signatur und gesperrten Partner.</summary>
    private static readonly Fehler Abgelehnt = Fehler.NichtAngemeldet("foederation.abgelehnt", "Die Anfrage ist nicht gültig signiert.");

    public async Task<Result<JsonNode?>> ExternAsync(string? kid, string? zeitstempel, string? einmalwert, string? signatur, string route, string inhalt, CancellationToken ct)
    {
        if (!Signatur.RouteGueltig(route))
        {
            return Fehler.NichtGefunden("foederation.route", "Diese Route gibt es nicht.");
        }

        if (string.IsNullOrEmpty(kid) || kid.Length != 16 || string.IsNullOrEmpty(signatur) || einmalwert is null || !Signatur.EinmalwertGueltig(einmalwert)
            || !long.TryParse(zeitstempel, NumberStyles.None, CultureInfo.InvariantCulture, out var ts))
        {
            return Abgelehnt;
        }

        var jetzt = zeit.GetUtcNow();
        if (!Signatur.ImFenster(ts, jetzt))
        {
            return Fehler.NichtAngemeldet("foederation.zeit", "Der Zeitstempel liegt ausserhalb des erlaubten Fensters (Uhrzeit prüfen).");
        }

        var p = await speicher.NachKidAsync(kid, ct);
        if (p is not { Art: Partnerart.Extern, Bereit: true } || p.Schluessel is null)
        {
            return Abgelehnt;
        }

        string? schluessel;
        try
        {
            schluessel = geheimnis.Lesen(p.Schluessel);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Abgelehnt;
        }

        if (schluessel is null || !Signatur.Pruefen(schluessel, ts, einmalwert, route, inhalt, signatur))
        {
            return Abgelehnt;
        }

        if (!await speicher.EinmalwertMerkenAsync(kid, einmalwert, jetzt, ct))
        {
            return Fehler.NichtAngemeldet("foederation.wiederholt", "Diese Anfrage wurde schon einmal empfangen.");
        }

        JsonNode? daten;
        try
        {
            daten = string.IsNullOrWhiteSpace(inhalt) ? null : JsonNode.Parse(inhalt);
        }
        catch (JsonException)
        {
            return Fehler.Validierung("foederation.inhalt", "Der Inhalt ist kein gültiges JSON.");
        }

        return await AusfuehrenAsync(p, route, daten, ct);
    }

    /// <summary>Anfrage eines anderen Mandanten derselben Plattform; der Mandant dieser Organisation ist gesetzt.</summary>
    public async Task<Result<JsonNode?>> InternAsync(string quelle, string route, JsonNode? daten, CancellationToken ct)
    {
        if (!Signatur.RouteGueltig(route))
        {
            return Fehler.NichtGefunden("foederation.route", "Diese Route gibt es nicht.");
        }

        var p = await speicher.NachInternerKennungAsync(quelle, ct);
        if (p is not { Bereit: true })
        {
            return Fehler.Verboten("foederation.keine_vereinbarung", "Mit dieser Organisation besteht keine aktive Vereinbarung.");
        }

        return await AusfuehrenAsync(p, route, daten, ct);
    }

    private async Task<Result<JsonNode?>> AusfuehrenAsync(Partner p, string route, JsonNode? daten, CancellationToken ct)
    {
        var ziel = routen.FirstOrDefault(r => r.Name == route);
        if (ziel is null)
        {
            return Fehler.NichtGefunden("foederation.route", "Diese Route gibt es nicht.");
        }

        return await ziel.VerarbeitenAsync(new Partneranfrage(p.Id, p.Name, daten, new PartnerFreigabe(p.AlleGruppen, p.Gruppen, p.Typen.ToDictionary(t => t.PartnerTyp, t => t.EigenerTyp))), ct);
    }
}

/// <summary>
/// Route «hello» (PO-01): Name, Version, Einsatztypen und die für den Partner freigegebenen Einsatzgruppen; mit
/// <c>rueck</c> prüft sie zusätzlich die Gegenrichtung mit einer eigenen Anfrage an den Partner.
/// </summary>
internal sealed class Begruessung(
    IFoederationSpeicher speicher,
    IPartnerKanal kanal,
    IEinsatzkonfiguration konfiguration,
    IGruppenVerzeichnis gruppen,
    IMandantKatalog katalog,
    IMandantKontext mandant,
    IEigeneInstanz instanz) : IPartnerroute
{
    public const string Route = "hello";

    public string Name => Route;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        var p = await speicher.PartnerAsync(anfrage.PartnerId, ct);
        if (p is null)
        {
            return Fehler.Verboten("foederation.keine_vereinbarung", "Mit dieser Organisation besteht keine aktive Vereinbarung.");
        }

        var eigene = await katalog.NachIdAsync(mandant.MandantId, ct);
        var k = await konfiguration.KonfigurationAsync(ct);
        var typen = new JsonArray(k.Einsatztypen.Where(t => t.Aktiv).OrderBy(t => t.Reihenfolge)
            .Select(t => (JsonNode)new JsonObject { ["id"] = t.Id.ToString(), ["name"] = t.Name }).ToArray());
        var freigegeben = new JsonArray((await gruppen.GruppenAsync(ct)).Where(g => g.Aktiv && p.DarfAufbieten(g.Id)).OrderBy(g => g.Name, StringComparer.CurrentCulture)
            .Select(g => (JsonNode)new JsonObject { ["id"] = g.Id.ToString(), ["name"] = g.Name }).ToArray());
        var antwort = new JsonObject
        {
            ["name"] = eigene?.Name ?? string.Empty,
            ["version"] = instanz.Version,
            ["typen"] = typen,
            ["gruppen"] = freigegeben,
            ["zuordnungen"] = p.Typen.Count,
        };

        if (anfrage.Daten?["rueck"]?.GetValueKind() == JsonValueKind.True)
        {
            var r = await kanal.SendenAsync(p, Route, new JsonObject { ["rueck"] = false }, ct);
            antwort["rueck"] = new JsonObject { ["ok"] = r.Ok, ["fehler"] = r.Fehlercode };
        }

        return antwort;
    }

    /// <summary>Liest die Antwort von «hello».</summary>
    internal static Partnerinfo? Lesen(JsonNode? daten, DateTimeOffset stand)
    {
        if (daten is not JsonObject o)
        {
            return null;
        }

        static List<Partnereintrag> Liste(JsonNode? n) =>
            n is JsonArray a
                ? a.OfType<JsonObject>().Select(e => new Partnereintrag(Text(e["id"], 64), Text(e["name"], 100))).Where(e => e.Id.Length > 0).Take(200).ToList()
                : [];

        int? zuordnungen = o["zuordnungen"] is JsonValue z && z.TryGetValue<int>(out var anzahl) ? anzahl : null;
        return new Partnerinfo(Text(o["name"], 150), Text(o["version"], 40), Liste(o["typen"]), Liste(o["gruppen"]), stand, zuordnungen);
    }

    private static string Text(JsonNode? n, int max)
    {
        var s = n is JsonValue v && v.TryGetValue<string>(out var t) ? t.Trim() : string.Empty;
        return s.Length > max ? s[..max] : s;
    }
}
