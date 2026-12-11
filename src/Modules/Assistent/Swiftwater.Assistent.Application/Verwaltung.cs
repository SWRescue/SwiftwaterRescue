using System.Diagnostics;
using Swiftwater.Assistent.Contracts;
using Swiftwater.Assistent.Domain;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Assistent.Application;

public sealed record AssistentVerwaltungAbfrage;

public sealed record AssistentSpeichernBefehl(Guid Akteur, AssistentSpeichernDto Daten);

public sealed record AssistentTestBefehl(Guid Akteur);

public sealed record AssistentVerbrauchAbfrage;

public sealed record AssistentModiAbfrage(Guid Akteur, Guid? EinsatzId);

public sealed record AssistentWahlBefehl(Guid Akteur, AssistentWahlDto Daten);

/// <summary>
/// Einstellungen des AI-Assistenten (AI-01, AI-04 bis AI-06): Anbieter, Freigaben je Rolle, Funktion und Einsatztyp,
/// Datenschutz je Einsatztyp, Verbrauch; dazu die Modi der Person und ihre eigene Wahl im Profil.
/// </summary>
public sealed class AssistentVerwaltung(
    IAssistentSpeicher speicher,
    ISprachmodell modell,
    IGeheimnisschutz geheimnis,
    IRollenVerzeichnis rollen,
    IBerechtigungen berechtigungen,
    IMitgliederVerzeichnis mitglieder,
    IEinsatzkonfiguration konfiguration,
    IEnumerable<IAssistentquelle> quellen,
    IApplikationslog log,
    TimeProvider zeit) :
    IHandler<AssistentVerwaltungAbfrage, AssistentVerwaltungDto>,
    IHandler<AssistentSpeichernBefehl, Erledigt>,
    IHandler<AssistentTestBefehl, AssistenttestDto>,
    IHandler<AssistentVerbrauchAbfrage, AssistentverbrauchDto>,
    IHandler<AssistentModiAbfrage, AssistentModiDto>,
    IHandler<AssistentWahlBefehl, Erledigt>
{
    private static readonly TimeZoneInfo Zeitzone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    /// <summary>Beginn des heutigen Tages in Schweizer Zeit.</summary>
    internal static DateTimeOffset HeuteAb(DateTimeOffset jetzt)
    {
        var lokal = TimeZoneInfo.ConvertTime(jetzt, Zeitzone);
        var mitternacht = lokal.Date;
        return new DateTimeOffset(mitternacht, Zeitzone.GetUtcOffset(mitternacht));
    }

    public async Task<Result<AssistentVerwaltungDto>> Handle(AssistentVerwaltungAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var benutzerrollen = await rollen.ImMandantAsync(ct);
        var k = await konfiguration.KonfigurationAsync(ct);
        var typen = k.Einsatztypen.OrderBy(t => t.Reihenfolge).Select(t => new AssistenttypDto(t.Id, t.Name)).ToList();
        var rollenliste = benutzerrollen.OrderBy(r => r.Name, StringComparer.CurrentCulture).Select(r => new AssistentrolleDto("u:" + r.Id, r.Name, false))
            .Concat(k.Spezialrollen.Where(s => s.Aktiv).OrderBy(s => s.Name, StringComparer.CurrentCulture).Select(s => new AssistentrolleDto("r:" + s.Id, s.Name, true)))
            .ToList();

        // Ohne gespeicherte Freigaben gilt der Standard: Systemadministration überall «Auf Abruf»
        var standard = e.Freigaben.Count == 0;
        var freigaben = standard
            ? (from r in benutzerrollen.Where(r => r.IstSystemadministrator)
               from f in Assistentfunktionen.Alle
               from b in typen.Select(t => t.Id.ToString()).Prepend(Assistentbereiche.Verwaltung)
               select new AssistentfreigabeDto("u:" + r.Id, f, b, Assistentmodus.AufAbruf)).ToList()
            : e.Freigaben.Select(f => new AssistentfreigabeDto(f.Rolle, f.Funktion, f.Bereich, (Assistentmodus)f.Modus)).ToList();
        var datenschutz = typen.Select(t => e.DatenschutzVon(t.Id)).Select(d => new AssistentdatenschutzDto(d.EinsatztypId, d.NamenErsetzen, d.KoordinatenRunden)).ToList();
        return new AssistentVerwaltungDto(Dto(e), freigaben, standard, datenschutz, rollenliste, typen);
    }

    public async Task<Result<Erledigt>> Handle(AssistentSpeichernBefehl befehl, CancellationToken ct)
    {
        var d = befehl.Daten;
        var e = await speicher.EinstellungenAsync(ct);

        // Schlüssel: leer = behalten, «-» = entfernen, sonst neu (geschützt gespeichert)
        string? schluessel = d.Schluessel switch
        {
            null or "" => null,
            "-" => string.Empty,
            { Length: > 500 } => "\0",
            var s => geheimnis.Schuetzen(s.Trim()),
        };
        if (schluessel == "\0")
        {
            return Fehler.Validierung("assistent.schluessel", "Der Schlüssel ist zu lang.");
        }

        var r = e.Aendern(d.Aktiv, d.Anbieter, d.BasisUrl, d.Modell, schluessel, d.WartezeitS, d.Antwortlaenge, d.ProTag, d.ProPersonTag);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        r = e.FreigabenSetzen(
            (d.Freigaben ?? []).Select(f => new Freigabe(f.Rolle ?? string.Empty, f.Funktion ?? string.Empty, f.Bereich ?? string.Empty, (Modus)f.Modus)),
            (d.Datenschutz ?? []).Select(x => new Datenschutz(x.EinsatztypId, x.NamenErsetzen, x.KoordinatenRunden)),
            [.. Assistentfunktionen.Alle]);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "assistent", $"Einstellungen des AI-Assistenten gespeichert ({(e.Bereit ? "eingeschaltet" : "ausgeschaltet")}).", befehl.Akteur, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<AssistenttestDto>> Handle(AssistentTestBefehl befehl, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        if (!e.Eingerichtet)
        {
            return Fehler.Konflikt("assistent.nicht_eingerichtet", "Der Assistent ist nicht eingerichtet (Modell und Basis-URL bzw. Schlüssel).");
        }

        var uhr = Stopwatch.StartNew();
        var a = await modell.FragenAsync(Zugang(e, geheimnis, 20), "Antworte nur mit OK.", [new("user", "Test")], ct);
        var ms = uhr.ElapsedMilliseconds;
        await log.SchreibenAsync(a.Ok ? Logstufe.Info : Logstufe.Warnung, "assistent", a.Ok ? "Verbindung zum AI-Anbieter geprüft." : $"Test des AI-Anbieters fehlgeschlagen ({a.Fehlercode}).", befehl.Akteur, ct);
        return new AssistenttestDto(a.Ok, a.Fehlercode, ms);
    }

    public async Task<Result<AssistentverbrauchDto>> Handle(AssistentVerbrauchAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var jetzt = zeit.GetUtcNow();
        var heute = HeuteAb(jetzt);
        var nutzungen = await speicher.NutzungenAsync(jetzt.AddDays(-30), ct);
        var funktionen = nutzungen.GroupBy(n => n.Funktion)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new AssistentverbrauchZeileDto(g.Key, g.Count(n => n.Zeit >= heute), g.Count(), g.Count(n => !n.Erfolg), g.Sum(n => (long)n.Eingabe + n.Ausgabe)))
            .ToList();
        var namen = (await mitglieder.ImMandantAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
        var personen = nutzungen.GroupBy(n => n.KontoId)
            .Select(g => new AssistentpersonDto(namen.GetValueOrDefault(g.Key) ?? "–", g.Count(n => n.Zeit >= heute), g.Count()))
            .OrderByDescending(p => p.Tage30).ThenBy(p => p.Name, StringComparer.CurrentCulture)
            .ToList();
        return new AssistentverbrauchDto(nutzungen.Count(n => n.Zeit >= heute), e.ProTag, funktionen, personen);
    }

    public async Task<Result<AssistentModiDto>> Handle(AssistentModiAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var b = await berechtigungen.ImMandantAsync(anfrage.Akteur, ct);
        var meine = await rollen.RollenVonAsync(anfrage.Akteur, ct);
        var wahl = (await speicher.WahlAsync(anfrage.Akteur, false, ct))?.Wahl ?? new Dictionary<string, Modus>();
        var bereiche = (await konfiguration.KonfigurationAsync(ct)).Einsatztypen.Select(t => t.Id.ToString()).Prepend(Freigaberegeln.Verwaltung).ToList();

        // Bereich der Ansicht: Einsatztyp des Einsatzes (mit Spezialrolle) oder Verwaltung
        Assistenteinsatz? einsatz = null;
        if (anfrage.EinsatzId is { } id)
        {
            foreach (var q in quellen)
            {
                einsatz ??= await q.EinsatzAsync(anfrage.Akteur, id, ct);
            }

            if (einsatz is null)
            {
                return Fehler.NichtGefunden("einsatz.nicht_gefunden", "Einsatz nicht gefunden.");
            }
        }

        var bereich = einsatz?.Bereich ?? Freigaberegeln.Verwaltung;
        var modi = new Dictionary<string, Assistentmodus>();
        var hoechst = new Dictionary<string, Assistentmodus>();
        foreach (var f in Assistentfunktionen.Alle)
        {
            var frei = Freigaberegeln.Modus(e.Freigaben, meine, b.IstSystemadministrator, einsatz?.Spezialrolle, f, bereich);
            modi[f] = e.Bereit ? (Assistentmodus)Freigaberegeln.MitWahl(frei, wahl, f) : Assistentmodus.Aus;
            hoechst[f] = (Assistentmodus)Freigaberegeln.Hoechst(e.Freigaben, meine, b.IstSystemadministrator, bereiche, f);
        }

        return new AssistentModiDto(e.Bereit, modi, hoechst, wahl.ToDictionary(w => w.Key, w => (Assistentmodus)w.Value));
    }

    public async Task<Result<Erledigt>> Handle(AssistentWahlBefehl befehl, CancellationToken ct)
    {
        var w = await speicher.WahlAsync(befehl.Akteur, true, ct);
        w!.Setzen((befehl.Daten.Wahl ?? new Dictionary<string, Assistentmodus>()).ToDictionary(x => x.Key, x => (Modus)x.Value), [.. Assistentfunktionen.Alle]);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    internal static Sprachzugang Zugang(Assistenteinstellungen e, IGeheimnisschutz geheimnis, int maxTokens) =>
        new(e.Anbieter, e.Url, e.Modell, geheimnis.Lesen(e.Schluessel), e.WartezeitS, maxTokens);

    private static AssistenteinstellungenDto Dto(Assistenteinstellungen e) =>
        new(e.Aktiv, e.Anbieter, e.BasisUrl, e.Modell, !string.IsNullOrEmpty(e.Schluessel), e.WartezeitS, e.Antwortlaenge, e.ProTag, e.ProPersonTag, e.Bereit);
}
