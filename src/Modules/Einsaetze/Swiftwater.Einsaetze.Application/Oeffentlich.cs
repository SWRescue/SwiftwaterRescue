using System.Security.Cryptography;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Stand der öffentlichen Ansicht eines Einsatzes (nur Einsatzleitung).</summary>
public sealed record OeffentlichAbfrage(Guid Akteur, Guid EinsatzId);

/// <summary>Öffentliche Ansicht ein- oder ausschalten bzw. umstellen (OE-01, OE-03).</summary>
public sealed record OeffentlichBefehl(Guid Akteur, Guid EinsatzId, OeffentlichAnfrage Daten);

/// <summary>Öffentliche Ansicht zum Token, ohne Anmeldung (OE-02, OE-05).</summary>
public sealed record OeffentlicheAnsichtAbfrage(string Token);

/// <summary>
/// Öffentliche Ansicht (OE-01 bis OE-05): Die Einsatzleitung schaltet einen Link ohne Login ein; Ausschalten entfernt ihn,
/// beim nächsten Einschalten gibt es einen neuen. Gezeigt wird nur, was zum Zuschauen nötig ist: keine Benutzer-IDs
/// (Ersatzkennungen je Link), keine Nachrichten ausser im Einsatzlog (falls eingeschaltet), kein Aufgebot.
/// </summary>
public sealed class OeffentlichHandler(EinsatzDienst dienst, IGeheimnisschutz schutz, IOrganisationsvorgaben vorgaben) :
    IHandler<OeffentlichAbfrage, OeffentlichDto>,
    IHandler<OeffentlichBefehl, OeffentlichDto>,
    IHandler<OeffentlicheAnsichtAbfrage, OeffentlicheAnsichtDto>,
    IOeffentlicheAnsicht
{
    public const int LogMax = 300;

    public static readonly Fehler Ungueltig = Fehler.NichtGefunden("oeffentlich.ungueltig", "Dieser Link ist ungültig oder die öffentliche Ansicht wurde beendet.");

    public async Task<Result<OeffentlichDto>> Handle(OeffentlichAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await LeitungAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        return Dto(await dienst.Speicher.OeffentlicherLinkVonEinsatzAsync(anfrage.EinsatzId, ct));
    }

    public async Task<Result<OeffentlichDto>> Handle(OeffentlichBefehl anfrage, CancellationToken ct)
    {
        var geladen = await LeitungAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var e = geladen.Wert.Einsatz;
        if (!e.Laeuft)
        {
            return Fehler.Konflikt("einsatz.beendet", "Der Einsatz ist beendet.");
        }

        var d = anfrage.Daten;
        var link = await dienst.Speicher.OeffentlicherLinkVonEinsatzAsync(e.Id, ct);
        var art = (link is not null, d.Ein) switch
        {
            (false, true) => "oeffentlich_ein",
            (true, false) => "oeffentlich_aus",
            (true, true) when link!.Anonym != d.Anonym || link.Log != d.Log => "oeffentlich_geaendert",
            _ => null,
        };
        string? token = null;
        if (d.Ein && link is null)
        {
            (link, token) = OeffentlicherLink.Erstellen(e.Id, null, null, d.Anonym, d.Log, schutz.Schuetzen, dienst.Jetzt);
            dienst.Speicher.Hinzufuegen(link);
        }
        else if (!d.Ein && link is not null)
        {
            dienst.Speicher.Entfernen(link);
            link = null;
        }
        else
        {
            link?.Einstellen(d.Anonym, d.Log);
        }

        if (art is not null)
        {
            dienst.Loggen(e.Id, anfrage.Akteur, art, d.Ein ? new Dictionary<string, string> { ["anonym"] = d.Anonym ? "1" : "0", ["log"] = d.Log ? "1" : "0" } : null);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(e.Id, ct);
        return link is null ? new OeffentlichDto(false, d.Anonym, d.Log, null) : Dto(link, token);
    }

    public async Task<Result<OeffentlicheAnsichtDto>> Handle(OeffentlicheAnsichtAbfrage anfrage, CancellationToken ct)
    {
        if (await dienst.OeffentlichLadenAsync(anfrage.Token, ct) is not var (link, k))
        {
            return Ungueltig;
        }

        if (k is null)
        {
            return new OeffentlicheAnsichtDto("wartet", link.Titel, null, null, null, null, null, link.Anonym, null, null, await vorgaben.GeschwindigkeitAsync(ct));
        }

        var e = k.Einsatz;
        if (!e.Laeuft)
        {
            return new OeffentlicheAnsichtDto("beendet", null, e.Typname, e.Typfarbe, e.Meldung, e.Alarmzeit, e.Beendet, link.Anonym, null, null, await vorgaben.GeschwindigkeitAsync(ct));
        }

        var lage = await LageAsync(link, k, ct);
        IReadOnlyList<EinsatzlogDto>? log = null;
        if (link.Log)
        {
            var namen = await dienst.NamenAsync(e.Id, k.Teilnahmen, ct);
            var zeilen = await dienst.LogMitNachrichtenAsync(e.Id, namen, null, ct);
            var pseudonyme = link.Anonym || e.IstAnonymisiert(Anonymisierungsstufen.Anzeige) ? await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct) : null;
            log = [.. zeilen.OrderByDescending(l => l.Zeit).ThenByDescending(l => l.Id).Take(LogMax)
                .Select(l => (pseudonyme is null ? l : pseudonyme.Log(l)) with { KontoId = null })];
        }

        return new OeffentlicheAnsichtDto("laeuft", null, e.Typname, e.Typfarbe, e.Meldung, e.Alarmzeit, null, link.Anonym, lage, log, await vorgaben.GeschwindigkeitAsync(ct));
    }

    public async Task<OeffentlichDto> PlanungAsync(Guid planungId, CancellationToken ct) =>
        Dto(await dienst.Speicher.OeffentlicherLinkVonPlanungAsync(planungId, ct));

    public async Task<Result<OeffentlichDto>> PlanungSetzenAsync(Guid planungId, string titel, OeffentlichAnfrage anfrage, CancellationToken ct)
    {
        var link = await dienst.Speicher.OeffentlicherLinkVonPlanungAsync(planungId, ct);
        string? token = null;
        if (anfrage.Ein && link is null)
        {
            (link, token) = OeffentlicherLink.Erstellen(null, planungId, titel, anfrage.Anonym, anfrage.Log, schutz.Schuetzen, dienst.Jetzt);
            dienst.Speicher.Hinzufuegen(link);
        }
        else if (!anfrage.Ein && link is not null)
        {
            dienst.Speicher.Entfernen(link);
            link = null;
        }
        else
        {
            link?.Einstellen(anfrage.Anonym, anfrage.Log);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return link is null ? new OeffentlichDto(false, anfrage.Anonym, anfrage.Log, null) : Dto(link, token);
    }

    public async Task PlanungEntfernenAsync(Guid planungId, CancellationToken ct)
    {
        if (await dienst.Speicher.OeffentlicherLinkVonPlanungAsync(planungId, ct) is { } link)
        {
            dienst.Speicher.Entfernen(link);
            await dienst.Speicher.SpeichernAsync(ct);
        }
    }

    /// <summary>Ersatzkennung einer Person je Link: stabil zum Folgen, ohne Rückschluss auf das Konto.</summary>
    internal static Guid Ersatz(Guid linkId, Guid kontoId)
    {
        Span<byte> daten = stackalloc byte[32];
        linkId.TryWriteBytes(daten[..16]);
        kontoId.TryWriteBytes(daten[16..]);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(daten, hash);
        return new Guid(hash[..16]);
    }

    private async Task<Result<EinsatzKontext>> LeitungAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        var f = EinsatzDienst.FunktionPruefen(k, EinsatzDienst.FunktionOeffentlich);
        if (!f.IstErfolg)
        {
            return f.Fehler;
        }

        return k.Leitung ? k : EinsatzDienst.KeineLeitung;
    }

    private OeffentlichDto Dto(OeffentlicherLink? link, string? token = null) =>
        link is null ? new OeffentlichDto(false, true, true, null) : new OeffentlichDto(true, link.Anonym, link.Log, token ?? schutz.Lesen(link.TokenGeschuetzt));

    private async Task<EinsatzLageDto> LageAsync(OeffentlicherLink link, EinsatzKontext k, CancellationToken ct)
    {
        var e = k.Einsatz;
        var anonym = link.Anonym || e.IstAnonymisiert(Anonymisierungsstufen.Anzeige);
        var mitglieder = anonym ? [] : await dienst.MitgliederAsync(ct);
        var kategorie = e.Kategorie;
        var optionen = k.Konfig.Einrueckoptionen.Where(o => o.Kategorie == kategorie)
            .Select(o => new OptionImEinsatzDto(o.Id, o.Name, o.StandortTeilen, o.Leitungsrechte, o.Zaehlt, o.Aktiv)).ToList();
        var rollen = k.Konfig.Spezialrollen.Where(r => r.Kategorie == kategorie)
            .Select(r => new RolleImEinsatzDto(r.Id, r.Name, r.Farbe, r.Leitung, r.Aktiv, r.Posten)).ToList();
        string Name(Teilnahme t) => anonym
            ? rollen.FirstOrDefault(r => r.Id == t.SpezialrolleId)?.Name ?? optionen.FirstOrDefault(o => o.Id == t.EinrueckoptionId)?.Name ?? "Einsatzkraft"
            : mitglieder.FirstOrDefault(m => m.KontoId == t.KontoId)?.Name ?? "?";

        // Standorte nur von Einrückoptionen, die den Standort teilen.
        var teilen = optionen.Where(o => o.StandortTeilen).Select(o => o.Id).ToHashSet();
        var kraefte = k.Aktive.OrderBy(t => t.Angenommen)
            .Select(t => teilen.Contains(t.EinrueckoptionId)
                ? new EinsatzkraftDto(Ersatz(link.Id, t.KontoId), Name(t), t.EinrueckoptionId, t.SpezialrolleId, t.Angenommen, k.IstLeitung(t.KontoId), t.Breite, t.Laenge, t.StandortZeit)
                : new EinsatzkraftDto(Ersatz(link.Id, t.KontoId), Name(t), t.EinrueckoptionId, t.SpezialrolleId, t.Angenommen, k.IstLeitung(t.KontoId), null, null, null))
            .ToList();
        IReadOnlyList<ExterneDto> externe = k.FunktionAn(EinsatzDienst.FunktionExterne)
            ? [.. (await dienst.Speicher.ExterneAsync(e.Id, ct)).Where(x => !x.Entfernt).Select(x => new ExterneDto(
                x.Id, anonym ? rollen.FirstOrDefault(r => r.Id == x.SpezialrolleId)?.Name ?? "Externe Einsatzkraft" : x.Name, null, x.SpezialrolleId, x.Kuerzel, x.Farbe, x.Breite, x.Laenge))]
            : [];
        IReadOnlyList<RettlingDto> rettlinge = k.FunktionAn(EinsatzDienst.FunktionRettlinge)
            ? [.. (await dienst.Speicher.RettlingeAsync(e.Id, ct)).Where(r => !r.Entfernt).OrderBy(r => r.Nummer).Select(r => new RettlingDto(
                r.Id, r.Nummer, anonym ? null : r.Name, anonym ? null : r.Beschreibung, r.Stand, r.Breite, r.Laenge, r.Gerettet))]
            : [];
        var ich = new IchImEinsatzDto(false, null, null, false, false, false, null, null);
        var einsatz = new EinsatzDto(e.Id, e.EinsatztypId, e.Typname, e.Typfarbe, e.Kategorie, e.Meldung, e.Alarmzeit, e.Gestartet, Guid.Empty, string.Empty, e.Beendet, null, false, false, [], [], e.Aufzeichnung);
        return new EinsatzLageDto(einsatz, k.Funktionen, ich, optionen, rollen, kraefte, externe, rettlinge, []);
    }
}
