using System.Text.Json;
using System.Text.Json.Nodes;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Planungen.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Application;

/// <summary>Was eine gemeinsame Übung des Typs bei den Partnern aufbieten kann (PO-10, Recht «Übungen vorbereiten»).</summary>
public sealed record PlanungPartnerOptionenAbfrage(Guid EinsatztypId);

/// <summary>Gemeinsame Übungen der Partner, in denen die Person zur Übungsleitung gehört (PO-10).</summary>
public sealed record PartnerplanungenAbfrage(Guid KontoId);

/// <summary>Inhalt der Partnerroute <c>planungen/leitung</c>.</summary>
internal static class Partneruebung
{
    public const string Route = "planungen/leitung";

    public sealed record Eintrag(string Titel, string Meldung, string Typname, DateTimeOffset? Beginn, DateTimeOffset? Ende, string? Ort, string? Angaben, DateTimeOffset? Gestartet, IReadOnlyList<Guid> Leitung);
}

/// <summary>
/// Gemeinsame Übungen (PO-10): Auswahl der Gruppen und der Übungsleitung bei Partnern sowie die nur lesende Sicht der
/// Übungsleitung eines Partners auf die vorbereitete Übung.
/// </summary>
public sealed class Partneruebungen(IPlanungsstart start, IPartnerverzeichnis? partner = null) :
    IHandler<PlanungPartnerOptionenAbfrage, IReadOnlyList<PartnerAufgebotDto>>,
    IHandler<PartnerplanungenAbfrage, IReadOnlyList<PartnerplanungDto>>
{
    public async Task<Result<IReadOnlyList<PartnerAufgebotDto>>> Handle(PlanungPartnerOptionenAbfrage anfrage, CancellationToken ct) =>
        Result<IReadOnlyList<PartnerAufgebotDto>>.Erfolg(await start.PartnerAsync(anfrage.EinsatztypId, ct));

    public async Task<Result<IReadOnlyList<PartnerplanungDto>>> Handle(PartnerplanungenAbfrage anfrage, CancellationToken ct)
    {
        var liste = new List<PartnerplanungDto>();
        if (partner is null)
        {
            return liste;
        }

        // Nacheinander: der Aufruf teilt sich den Datenbankkontext dieser Anfrage
        foreach (var p in (await partner.PartnerAsync(ct)).Where(p => p.Bereit))
        {
            var antwort = await partner.SendenAsync(p.Id, Partneruebung.Route, null, ct);
            if (!antwort.Ok)
            {
                continue;
            }

            List<Partneruebung.Eintrag>? eintraege = null;
            try
            {
                eintraege = antwort.Daten?.Deserialize<List<Partneruebung.Eintrag>>(JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                // Partner mit ungültiger Antwort auslassen
            }

            liste.AddRange((eintraege ?? []).Where(e => e.Leitung?.Contains(anfrage.KontoId) == true)
                .Select(e => new PartnerplanungDto(p.Name, e.Titel, e.Meldung, e.Typname, e.Beginn, e.Ende, e.Ort, e.Angaben, e.Gestartet)));
        }

        return liste.OrderBy(e => e.Beginn ?? DateTimeOffset.MaxValue).ThenBy(e => e.Titel, StringComparer.CurrentCulture).ToList();
    }
}

/// <summary>
/// Partnerroute <c>planungen/leitung</c> (PO-10): vorbereitete und laufende Übungen, in denen der anfragende Partner
/// Personen in der Übungsleitung hat, mit deren Kennungen; der Partner filtert nach der angemeldeten Person.
/// </summary>
public sealed class PlanungenLeitungRoute(IPlanungenSpeicher speicher, IEinsatzkonfiguration konfiguration, ISystemstart einsaetze) : IPartnerroute
{
    public string Name => Partneruebung.Route;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        var liste = new List<Partneruebung.Eintrag>();
        foreach (var p in await speicher.PlanungenAsync(ct))
        {
            if (p.Partner.FirstOrDefault(x => x.PartnerId == anfrage.PartnerId) is not { Leitung.Count: > 0 } eintrag
                || (p.EinsatzId is { } id && (await einsaetze.EinsatzAsync(id, ct))?.Laeuft != true))
            {
                continue;
            }

            var typ = (await konfiguration.EinsatztypAsync(p.EinsatztypId, ct))?.Name ?? string.Empty;
            liste.Add(new Partneruebung.Eintrag(p.Titel, p.Meldung, typ, p.Beginn, p.Ende, p.Ort, p.Angaben, p.Gestartet, eintrag.Leitung));
        }

        return JsonSerializer.SerializeToNode(liste, JsonSerializerOptions.Web);
    }
}
