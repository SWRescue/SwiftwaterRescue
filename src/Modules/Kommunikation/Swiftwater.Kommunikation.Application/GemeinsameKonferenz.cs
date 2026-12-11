using System.Text.Json;
using System.Text.Json.Nodes;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Kommunikation.Contracts;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Application;

/// <summary>Zugang zur gemeinsamen Konferenz eines gemeinsamen Einsatzes (PO-09).</summary>
public sealed record GemeinsameKonferenzBefehl(Guid Akteur, Guid EinsatzId);

/// <summary>
/// Gemeinsame Live-Konferenz aller Organisationen eines gemeinsamen Einsatzes (PO-09): Raum <c>swf&lt;Schlüssel&gt;</c>
/// auf dem LiveKit des Gastgebers, ohne Konferenz dort auf dem ersten Mitglied, das eine eingerichtet hat. Wer die
/// Konferenz nicht selbst anbietet, holt den Zugang über den Partnerkanal; das Geheimnis verlässt den Server nie.
/// </summary>
internal static class GemeinsameKonferenz
{
    public const string Route = "funk/konferenz";

    public static readonly Fehler VerbundFehlt = Fehler.NichtGefunden("einsatz.verbund_fehlt", "Dieser Einsatz ist kein gemeinsamer Einsatz.");

    public static string Raum(Guid schluessel) => $"swf{schluessel:N}";

    /// <summary>Zugang auf dem eigenen LiveKit oder null, wenn hier keine Konferenz eingerichtet ist.</summary>
    public static KonferenzDto? Ausstellen(Funkeinstellungen e, IGeheimnisschutz schutz, Daten d, DateTimeOffset jetzt)
    {
        if (Funkregeln.Medien(e, schutz) is not { } m)
        {
            return null;
        }

        var raum = Raum(d.Schluessel);
        var token = LivekitToken.Erzeugen(m.Schluessel, m.Geheimnis, d.Identitaet, d.Name, raum, d.Sprechen, jetzt, TimeSpan.FromHours(6));
        return new KonferenzDto(Funkregeln.ClientUrl(m.Url), token, raum, d.Identitaet, d.Sprechen);
    }

    /// <summary>Fragt die genannten Partner der Reihe nach, bis einer einen Zugang ausstellt.</summary>
    public static async Task<KonferenzDto?> ErfragenAsync(IPartnerverzeichnis partner, IEnumerable<Guid> partnerIds, Daten d, CancellationToken ct)
    {
        var daten = JsonSerializer.SerializeToNode(d, JsonSerializerOptions.Web);
        foreach (var id in partnerIds)
        {
            var antwort = await partner.SendenAsync(id, Route, daten?.DeepClone(), ct);
            if (!antwort.Ok)
            {
                continue;
            }

            try
            {
                if (antwort.Daten?.Deserialize<KonferenzDto>(JsonSerializerOptions.Web) is { Token.Length: > 0 } dto)
                {
                    return dto;
                }
            }
            catch (JsonException)
            {
                // nächster Partner
            }
        }

        return null;
    }

    public sealed record Daten(Guid Schluessel, string Identitaet, string Name, bool Sprechen);
}

/// <summary>Zugang zur gemeinsamen Konferenz für einen Partner (PO-09).</summary>
public sealed class FunkKonferenzRoute(
    IKommunikationSpeicher speicher,
    IGeheimnisschutz schutz,
    IVerbundZugriff verbunde,
    IPartnerverzeichnis partner,
    TimeProvider zeit) : IPartnerroute
{
    public string Name => GemeinsameKonferenz.Route;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        GemeinsameKonferenz.Daten? d = null;
        try
        {
            d = anfrage.Daten?.Deserialize<GemeinsameKonferenz.Daten>(JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            // unten als ungültig gemeldet
        }

        if (d is null || string.IsNullOrWhiteSpace(d.Identitaet) || d.Identitaet.Length > 100 || string.IsNullOrWhiteSpace(d.Name) || d.Name.Length > 300)
        {
            return Fehler.Validierung("foederation.anfrage_ungueltig", "Die Anfrage des Partners ist ungültig.");
        }

        if (await verbunde.FuerPartnerAsync(d.Schluessel, anfrage.PartnerId, ct) is not { Beendet: false } verbund)
        {
            return Fehler.Verboten("foederation.verbund_fremd", "Dieser gemeinsame Einsatz gehört einer anderen Organisation.");
        }

        var dto = GemeinsameKonferenz.Ausstellen(await speicher.FunkeinstellungenAsync(ct), schutz, d, zeit.GetUtcNow());
        if (dto is null && verbund.Gastgeber)
        {
            // Ohne eigene Konferenz vermittelt der Gastgeber an ein Mitglied, das eine anbietet
            dto = await GemeinsameKonferenz.ErfragenAsync(partner, verbund.Partner.Where(p => p != anfrage.PartnerId), d, ct);
        }

        return dto is null ? Funkregeln.KonferenzAus : JsonSerializer.SerializeToNode(dto, JsonSerializerOptions.Web);
    }
}
