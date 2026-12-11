using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Nodes;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

internal static partial class Verbundformat
{
    public const string Lage = "einsatz/lage";
    public const string Rettling = "einsatz/rettling";

    public sealed record LageDaten(Guid Schluessel);

    public sealed record LageAntwort(IReadOnlyList<PartnerlageDto> Lagen);

    /// <summary>Ganzer Stand eines gemeinsamen Rettlings; der Empfänger gleicht ab und protokolliert die Unterschiede.</summary>
    public sealed record RettlingDaten(
        Guid Schluessel,
        Guid Kennung,
        string? Name,
        string? Beschreibung,
        double? Breite,
        double? Laenge,
        bool Gerettet,
        bool Entfernt,
        string Organisation,
        string? Person);
}

/// <summary>Kurzzeitiger Zwischenspeicher der Lagen der Partner, damit das Polling der Karte die Partner nicht überlastet.</summary>
public sealed class Partnerlagecache
{
    public static readonly TimeSpan Dauer = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<(Guid Einsatz, Guid? Ausser), (DateTimeOffset Zeit, IReadOnlyList<PartnerlageDto> Lagen)> _eintraege = new();

    internal IReadOnlyList<PartnerlageDto>? Lesen(Guid einsatz, Guid? ausser, DateTimeOffset jetzt) =>
        _eintraege.TryGetValue((einsatz, ausser), out var e) && jetzt - e.Zeit < Dauer ? e.Lagen : null;

    internal void Schreiben(Guid einsatz, Guid? ausser, DateTimeOffset jetzt, IReadOnlyList<PartnerlageDto> lagen)
    {
        // Alte Einträge abräumen, damit der Speicher nicht wächst
        foreach (var alt in _eintraege.Where(e => jetzt - e.Value.Zeit > Dauer * 12).Select(e => e.Key).ToList())
        {
            _eintraege.TryRemove(alt, out _);
        }

        _eintraege[(einsatz, ausser)] = (jetzt, lagen);
    }
}

/// <summary>
/// Lage der Partner im gemeinsamen Einsatz (PO-06, PO-07): Einsatzkräfte, Externe, Markierungen, PLS und feste
/// Standorte, nur lesend. Der Gastgeber fragt die Partner ab, ein Mitglied den Gastgeber.
/// </summary>
public sealed class Partnerlagedienst(EinsatzDienst dienst, Partnerlagecache cache, ILagestand? lage = null, IPartnerverzeichnis? partner = null)
{
    /// <summary>Lagen der übrigen Organisationen für die Karte; leer ohne gemeinsamen Einsatz.</summary>
    public async Task<Result<IReadOnlyList<PartnerlageDto>>> AbfragenAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (k.Ich is null && !k.Einsatz.Uebungsleitung.Contains(akteur) && !k.Rechte.Rechte.Contains(Rechte.JedenEinsatzLeiten))
        {
            return EinsatzDienst.KeineTeilnahme;
        }

        if (partner is null || await dienst.Speicher.VerbundAsync(einsatzId, ct) is not { } verbund)
        {
            return Result<IReadOnlyList<PartnerlageDto>>.Erfolg([]);
        }

        return Result<IReadOnlyList<PartnerlageDto>>.Erfolg(await SammelnAsync(verbund, null, ct));
    }

    /// <summary>Lagen der übrigen Organisationen ausser <paramref name="ausser"/> (über den Zwischenspeicher).</summary>
    internal async Task<IReadOnlyList<PartnerlageDto>> SammelnAsync(Verbund verbund, Guid? ausser, CancellationToken ct)
    {
        if (partner is null)
        {
            return [];
        }

        if (cache.Lesen(verbund.EinsatzId, ausser, dienst.Jetzt) is { } gespeichert)
        {
            return gespeichert;
        }

        var daten = Verbundformat.Node(new Verbundformat.LageDaten(verbund.Schluessel));
        var lagen = new List<PartnerlageDto>();
        if (verbund.Gastgeber)
        {
            // Nacheinander: der Aufruf teilt sich den Datenbankkontext dieser Anfrage
            foreach (var p in verbund.Partner.Where(p => p.PartnerId != ausser && !p.Beendet).ToList())
            {
                if (p.EinsatzId is null)
                {
                    lagen.Add(Leer(p.Name, p.Fehler ?? "foederation.nicht_erreichbar"));
                    continue;
                }

                var antwort = await partner.SendenAsync(p.PartnerId, Verbundformat.Lage, daten?.DeepClone(), ct);
                lagen.AddRange(Lesen(antwort, p.Name).Take(1));
            }
        }
        else if (verbund.GastgeberPartnerId is { } g && verbund.Beendet is null)
        {
            lagen.AddRange(Lesen(await partner.SendenAsync(g, Verbundformat.Lage, daten, ct), verbund.GastgeberName));
        }

        cache.Schreiben(verbund.EinsatzId, ausser, dienst.Jetzt, lagen);
        return lagen;
    }

    /// <summary>Eigene Lage für die Partner.</summary>
    internal async Task<PartnerlageDto> EigeneAsync(Guid einsatzId, CancellationToken ct)
    {
        var organisation = partner is null ? string.Empty : await partner.EigenerNameAsync(ct);
        if (await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { } einsatz)
        {
            return Leer(organisation, "einsatz.nicht_gefunden");
        }

        var k = await dienst.KontextAsync(Guid.Empty, einsatz, ct);
        var namen = (await dienst.MitgliederAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
        var kraefte = k.Aktive.Select(t =>
        {
            var rolle = k.Konfig.Spezialrollen.FirstOrDefault(r => r.Id == t.SpezialrolleId);
            return new PartnerkraftDto(t.Id, namen.GetValueOrDefault(t.KontoId, "?"), rolle?.Name, rolle?.Farbe, t.Breite, t.Laenge, t.StandortZeit);
        }).ToList();
        IReadOnlyList<PartnerexterneDto> externe = k.FunktionAn(EinsatzDienst.FunktionExterne)
            ? [.. (await dienst.Speicher.ExterneAsync(einsatzId, ct)).Where(x => !x.Entfernt).Select(x => new PartnerexterneDto(x.Id, x.Name, x.Kuerzel, x.Farbe, x.Breite, x.Laenge))]
            : [];
        PartnerPlsDto? pls = null;
        IReadOnlyList<PartnermarkierungDto> markierungen = [];
        IReadOnlyList<PartnerstandortDto> standorte = [];
        if (lage is not null)
        {
            var stand = await lage.StandAsync(einsatzId, ct);
            pls = stand.Pls is { } p ? new PartnerPlsDto(p.Breite, p.Laenge, p.Zeit) : null;
            markierungen = [.. stand.Markierungen.Select(m => new PartnermarkierungDto(m.Id, m.Form.ToString(), m.Name, m.Farbe, m.Symbol, m.Punkte))];
            standorte = [.. (await lage.FesteStandorteAsync(ct)).Select(s => new PartnerstandortDto(s.Id, s.Name, s.Kuerzel, s.Farbe, s.Form.ToString(), s.Punkte, s.Breite, s.Laenge))];
        }

        return new PartnerlageDto(organisation, null, dienst.Jetzt, pls, markierungen, kraefte, externe, standorte);
    }

    private static PartnerlageDto Leer(string organisation, string fehler) => new(organisation, fehler, null, null, [], [], [], []);

    private static IReadOnlyList<PartnerlageDto> Lesen(Partnerantwort antwort, string name)
    {
        if (!antwort.Ok)
        {
            return [Leer(name, antwort.Fehlercode ?? "foederation.nicht_erreichbar")];
        }

        var gelesen = Verbundformat.Lesen<Verbundformat.LageAntwort>(antwort.Daten);
        return !gelesen.IstErfolg ? [Leer(name, gelesen.Fehler.Code)] : gelesen.Wert.Lagen ?? [];
    }
}

/// <summary>Lage für einen Partner (PO-06): die eigene, beim Gastgeber auch die der übrigen Partner.</summary>
public sealed class VerbundLageRoute(EinsatzDienst dienst, Partnerlagedienst lagen) : IPartnerroute
{
    public string Name => Verbundformat.Lage;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        var gelesen = Verbundformat.Lesen<Verbundformat.LageDaten>(anfrage.Daten);
        if (!gelesen.IstErfolg)
        {
            return gelesen.Fehler;
        }

        if (await VerbundNachrichtRoute.VerbundAsync(dienst, anfrage, gelesen.Wert.Schluessel, ct) is not { } verbund)
        {
            return Fehler.Verboten("foederation.verbund_fremd", "Dieser gemeinsame Einsatz gehört einer anderen Organisation.");
        }

        var eigene = await lagen.EigeneAsync(verbund.EinsatzId, ct);
        IReadOnlyList<PartnerlageDto> uebrige = verbund.Gastgeber ? await lagen.SammelnAsync(verbund, anfrage.PartnerId, ct) : [];
        return Verbundformat.Node(new Verbundformat.LageAntwort([eigene, .. uebrige]));
    }
}

/// <summary>Gemeinsamer Rettling von einem Partner (PO-08): anlegen bzw. abgleichen; der Gastgeber gibt ihn weiter.</summary>
public sealed class VerbundRettlingRoute(EinsatzDienst dienst, Verbunddienst verbunddienst) : IPartnerroute
{
    public string Name => Verbundformat.Rettling;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        var gelesen = Verbundformat.Lesen<Verbundformat.RettlingDaten>(anfrage.Daten);
        if (!gelesen.IstErfolg)
        {
            return gelesen.Fehler;
        }

        var d = gelesen.Wert;
        if (await VerbundNachrichtRoute.VerbundAsync(dienst, anfrage, d.Schluessel, ct) is not { } verbund)
        {
            return Fehler.Verboten("foederation.verbund_fremd", "Dieser gemeinsame Einsatz gehört einer anderen Organisation.");
        }

        if (await dienst.Speicher.EinsatzAsync(verbund.EinsatzId, ct) is { Laeuft: true } einsatz
            && (await dienst.KontextAsync(Guid.Empty, einsatz, ct)).FunktionAn(EinsatzDienst.FunktionRettlinge))
        {
            var ergebnis = Abgleichen(einsatz, d, await dienst.Speicher.RettlingeAsync(einsatz.Id, ct));
            if (!ergebnis.IstErfolg)
            {
                return ergebnis.Fehler;
            }

            await dienst.Speicher.SpeichernAsync(ct);
            await dienst.Meldungen.GeaendertAsync(einsatz.Id, ct);
        }

        if (verbund.Gastgeber)
        {
            await verbunddienst.WeitergebenAsync(verbund, Name, anfrage.Daten, anfrage.PartnerId, ct);
        }

        return (JsonNode?)null;
    }

    private Result Abgleichen(Einsatz einsatz, Verbundformat.RettlingDaten d, IReadOnlyList<Rettling> liste)
    {
        var von = new Dictionary<string, string>
        {
            ["von"] = string.IsNullOrWhiteSpace(d.Person) ? d.Organisation : $"{d.Person} ({d.Organisation})",
        };
        var r = liste.FirstOrDefault(x => x.VerbundKennung == d.Kennung);
        if (r is null)
        {
            if (d.Entfernt)
            {
                return Result.Erfolg();
            }

            var neu = Rettling.Erfassen(einsatz.Id, liste.Count == 0 ? 1 : liste.Max(x => x.Nummer) + 1, d.Name, d.Beschreibung);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            r = neu.Wert;
            r.Teilen(d.Kennung);
            dienst.Speicher.Hinzufuegen(r);
            Loggen("rettling_neu");
        }
        else if (r.Entfernt)
        {
            return Result.Erfolg();
        }
        else if (r.Name != d.Name || r.Beschreibung != d.Beschreibung)
        {
            var geaendert = r.Aendern(d.Name, d.Beschreibung);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler;
            }
        }

        if (r.Breite != d.Breite || r.Laenge != d.Laenge)
        {
            var fundort = r.FundortSetzen(d.Breite, d.Laenge);
            if (!fundort.IstErfolg)
            {
                return fundort.Fehler;
            }

            Loggen(d.Breite is null ? "rettling_fundort_weg" : "rettling_fundort");
            if (r is { Breite: { } breite, Laenge: { } laenge })
            {
                Aufzeichnen.Punkt(dienst, einsatz, Spurart.Rettling, r.Id.ToString(), null, breite, laenge, dienst.Jetzt);
            }
        }

        if ((r.Gerettet is not null) != d.Gerettet)
        {
            r.GerettetSetzen(d.Gerettet, dienst.Jetzt);
            Loggen(d.Gerettet ? "rettling_gerettet" : "rettling_vermisst");
        }

        if (d.Entfernt)
        {
            r.Entfernen();
            Loggen("rettling_entfernt");
        }

        return Result.Erfolg();

        void Loggen(string art) => dienst.Loggen(einsatz.Id, null, art, new Dictionary<string, string>(von)
        {
            ["name"] = r.Name ?? string.Empty,
            ["nummer"] = r.Nummer.ToString(CultureInfo.InvariantCulture),
        });
    }
}

/// <summary>Lage der Partnerorganisationen im gemeinsamen Einsatz (PO-06, PO-07).</summary>
public sealed record PartnerlageAbfrage(Guid Akteur, Guid EinsatzId);

public sealed class PartnerlageAbfrageHandler(Partnerlagedienst lagen) : IHandler<PartnerlageAbfrage, IReadOnlyList<PartnerlageDto>>
{
    public Task<Result<IReadOnlyList<PartnerlageDto>>> Handle(PartnerlageAbfrage anfrage, CancellationToken ct) =>
        lagen.AbfragenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
}
