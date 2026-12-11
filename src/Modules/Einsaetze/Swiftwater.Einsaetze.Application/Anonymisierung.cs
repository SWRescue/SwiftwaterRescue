using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Pseudonyme und Textersatz eines Einsatzes (LO-07). Pseudonyme sind aus Einsatz und Nummer abgeleitet und werden nicht
/// gespeichert: Eine Zuordnungstabelle hielte die Verbindung zum Konto fest. Nummer 1 bis n sind die Teilnehmenden nach
/// ihrem ersten Eintritt («Einsatzkraft n»), Nummer 0 steht für alle übrigen Konten («Person»). Pseudonyme bilden auf sich
/// selbst ab, deshalb sind wiederholte Läufe unschädlich.
/// </summary>
public sealed class Anonymisierungskontext
{
    public const string Person = "Person";

    private readonly Guid _einsatzId;
    private readonly Dictionary<Guid, int> _nummern = [];
    private readonly Dictionary<Guid, string> _bezeichnungen;
    private readonly HashSet<Guid> _konten;
    private readonly Dictionary<string, string> _ersatz = new(StringComparer.OrdinalIgnoreCase);
    private readonly Regex? _namen;

    public Anonymisierungskontext(
        Guid einsatzId,
        IReadOnlyCollection<Teilnahme> teilnahmen,
        IReadOnlyDictionary<Guid, string> namen,
        IReadOnlyCollection<Rettling> rettlinge,
        IReadOnlyCollection<Externe> externe)
    {
        _einsatzId = einsatzId;
        foreach (var konto in Reihenfolge(teilnahmen))
        {
            _nummern[konto] = _nummern.Count + 1;
        }

        _bezeichnungen = Bezeichnungen(einsatzId, teilnahmen).ToDictionary();
        _konten = [.. namen.Keys, .. _nummern.Keys];

        foreach (var (id, name) in namen)
        {
            Merken(name, Bezeichnung(id));
        }

        foreach (var r in rettlinge)
        {
            Merken(r.Name, $"Rettling {r.Nummer}");
        }

        var i = 0;
        foreach (var x in externe.OrderBy(x => x.Id))
        {
            Merken(x.Name, ExterneBezeichnung(++i));
        }

        if (_ersatz.Count > 0)
        {
            // Längere Namen zuerst, damit «Anna Muster» vor «Anna» ersetzt wird
            var muster = string.Join('|', _ersatz.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape));
            _namen = new Regex($@"(?<![\p{{L}}\p{{N}}])(?:{muster})(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        }
    }

    public static string ExterneBezeichnung(int nummer) => $"Externe {nummer}";

    /// <summary>Teilnehmende Konten in der Reihenfolge ihres ersten Eintritts.</summary>
    public static IEnumerable<Guid> Reihenfolge(IEnumerable<Teilnahme> teilnahmen) =>
        teilnahmen.OrderBy(t => t.ErstAngenommen ?? t.Angenommen).ThenBy(t => t.Id).Select(t => t.KontoId).Distinct();

    /// <summary>Pseudonym Nummer <paramref name="nummer"/> des Einsatzes.</summary>
    public static Guid Pseudonym(Guid einsatzId, int nummer)
    {
        Span<byte> eingabe = stackalloc byte[20];
        einsatzId.TryWriteBytes(eingabe);
        BitConverter.TryWriteBytes(eingabe[16..], nummer);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(eingabe, hash);
        return new Guid(hash[..16]);
    }

    /// <summary>Bezeichnungen aller Pseudonyme des Einsatzes, für die Anzeige.</summary>
    public static IEnumerable<KeyValuePair<Guid, string>> Bezeichnungen(Guid einsatzId, IEnumerable<Teilnahme> teilnahmen)
    {
        yield return new(Pseudonym(einsatzId, 0), Person);
        var n = 0;
        foreach (var _ in Reihenfolge(teilnahmen))
        {
            n++;
            yield return new(Pseudonym(einsatzId, n), $"Einsatzkraft {n}");
        }
    }

    public Guid PseudonymVon(Guid id) =>
        id == Guid.Empty || _bezeichnungen.ContainsKey(id) ? id
        : Pseudonym(_einsatzId, _nummern.GetValueOrDefault(id));

    public string Bezeichnung(Guid id) => _bezeichnungen.GetValueOrDefault(PseudonymVon(id), Person);

    /// <summary>Kennung eines Kontos oder Pseudonyms dieses Einsatzes (andere Kennungen bleiben in Logdaten stehen).</summary>
    public bool IstKonto(Guid id) => _konten.Contains(id) || _bezeichnungen.ContainsKey(id);

    public string Text(string text) =>
        _namen is null || string.IsNullOrEmpty(text) ? text : _namen.Replace(text, m => _ersatz.GetValueOrDefault(m.Value, m.Value));

    public Anonymisierungsauftrag Auftrag(string stufe) => new(_einsatzId, stufe, PseudonymVon, Bezeichnung, Text);

    private void Merken(string? name, string ersatz)
    {
        name = name?.Trim();
        if (name is { Length: >= 2 } && !_ersatz.ContainsKey(name))
        {
            _ersatz[name] = ersatz;
        }
    }
}

/// <summary>Wendet Stufen der Anonymisierung auf beendete Einsätze an (LO-07 bis LO-09, LO-23).</summary>
public sealed class Anonymisierer(EinsatzDienst dienst, IEinsatzsicherung sicherung, Reviewsiegel siegel, IEnumerable<IEinsatzAnonymisierung> module)
{
    public const string Manuell = "manuell";
    public const string Automatisch = "automatisch";

    /// <summary>Schlüssel von Logdaten mit Freitext; sie werden in der Stufe «Freitexte» entfernt.</summary>
    private static readonly HashSet<string> Freitextschluessel = ["bemerkung", "beschreibung", "betreff", "absender", "text", "titel", "grund"];

    private static readonly JsonSerializerOptions JsonOptionen = new(JsonSerializerDefaults.Web);

    public static readonly Fehler KeineAufzeichnung =
        Fehler.Validierung("anonymisierung.keine_aufzeichnung", "Der Einsatz hat keine Aufzeichnung.");

    public static readonly Fehler NichtAngeboten =
        Fehler.Validierung("anonymisierung.nicht_angeboten", "Diese Stufe ist in der Organisation ausgeschaltet.");

    /// <summary>Stufen, die zum Einsatz passen: Replay und Aufzeichnung nur mit Aufzeichnung.</summary>
    public static bool Anwendbar(Einsatz e, string stufe) =>
        e.Aufgezeichnet || stufe is not (Anonymisierungsstufen.Replay or Anonymisierungsstufen.Aufzeichnung);

    /// <summary>Offene, angebotene und anwendbare Stufen eines beendeten Einsatzes.</summary>
    public static IReadOnlyList<string> Offen(Einsatz e, Anonymisierungseinstellung einstellung) =>
        [.. Anonymisierungsstufen.Alle.Where(s => !e.IstAnonymisiert(s) && einstellung.Angeboten(s) && Anwendbar(e, s))];

    /// <summary>
    /// Wendet eine Stufe an, vorher die Stufen, auf denen sie aufbaut. Zuerst ändern die anderen Module ihre Daten, zuletzt
    /// wird die Stufe am Einsatz vermerkt: Scheitert ein Modul, bleibt die Stufe offen und wird erneut angewendet.
    /// </summary>
    /// <returns>Anzahl angewendeter Stufen.</returns>
    public async Task<Result<int>> AnwendenAsync(Guid einsatzId, string stufe, string wie, int? tage, Anonymisierungseinstellung einstellung, CancellationToken ct)
    {
        if (!Anonymisierungsstufen.Alle.Contains(stufe))
        {
            return Fehler.Validierung("anonymisierung.stufe_ungueltig", "Unbekannte Stufe der Anonymisierung.");
        }

        if (await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { } e)
        {
            return EinsatzDienst.NichtGefunden;
        }

        if (e.Laeuft)
        {
            return Fehler.Konflikt("anonymisierung.einsatz_laeuft", "Nur beendete Einsätze lassen sich anonymisieren.");
        }

        if (e.IstAnonymisiert(stufe))
        {
            return 0;
        }

        if (!einstellung.Angeboten(stufe))
        {
            return NichtAngeboten;
        }

        if (!Anwendbar(e, stufe))
        {
            return KeineAufzeichnung;
        }

        // LO-23: vor der ersten endgültigen Stufe sichern; scheitert die Sicherung, wird nicht anonymisiert
        if (Anonymisierungsstufen.IstEndgueltig(stufe) && einstellung.Sichern(e.EinsatztypId) && !await sicherung.VorhandenAsync(e.Id, ct))
        {
            var gesichert = await sicherung.SichernAsync(e.Id, ct);
            if (!gesichert.IstErfolg)
            {
                return gesichert.Fehler;
            }

            // Der Export liest ohne Nachverfolgung und leert dabei die Nachverfolgung: neu laden
            e = await dienst.Speicher.EinsatzAsync(einsatzId, ct) ?? throw new InvalidOperationException("Einsatz nach der Sicherung nicht gefunden.");
        }

        // LO-11: vor der ersten Stufe ausser «Aufzeichnung» ein freigegebenes Review als PDF sichern (nach dem Export,
        // der die Nachverfolgung leert); scheitert das, wird nicht anonymisiert
        if (stufe != Anonymisierungsstufen.Aufzeichnung)
        {
            var versiegelt = await siegel.SichernAsync(e, ct);
            if (!versiegelt.IstErfolg)
            {
                return versiegelt.Fehler;
            }
        }

        var angewendet = 0;
        foreach (var vorher in Voraussetzungen(e, stufe).Where(v => !e.IstAnonymisiert(v)))
        {
            var r = await AnwendenAsync(einsatzId, vorher, wie, tage, einstellung, ct);
            if (!r.IstErfolg)
            {
                return r.Fehler;
            }

            angewendet += r.Wert;
        }

        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([e.Id], ct);
        var rettlinge = await dienst.Speicher.RettlingeAsync(e.Id, ct);
        var externe = await dienst.Speicher.ExterneAsync(e.Id, ct);
        var kontext = new Anonymisierungskontext(e.Id, teilnahmen, await dienst.AlleNamenAsync(ct), rettlinge, externe);

        await EigeneDatenAsync(e, stufe, kontext, teilnahmen, rettlinge, externe, ct);
        var auftrag = kontext.Auftrag(stufe);
        foreach (var modul in module)
        {
            await modul.AnonymisierenAsync(auftrag, ct);
        }

        var vermerkt = e.StufeVermerken(stufe);
        if (!vermerkt.IstErfolg)
        {
            return vermerkt.Fehler;
        }

        var daten = new Dictionary<string, string> { ["stufe"] = stufe, ["wie"] = wie };
        if (tage is { } t)
        {
            daten["tage"] = t.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        dienst.Loggen(e.Id, null, "anonymisiert", daten);
        await dienst.Speicher.SpeichernAsync(ct);
        return angewendet + 1;
    }

    private static IEnumerable<string> Voraussetzungen(Einsatz e, string stufe) => stufe switch
    {
        Anonymisierungsstufen.Freitexte => [Anonymisierungsstufen.Protokoll],
        Anonymisierungsstufen.Teilnahmen => e.Aufgezeichnet
            ? [Anonymisierungsstufen.Replay, Anonymisierungsstufen.Protokoll]
            : [Anonymisierungsstufen.Protokoll],
        _ => [],
    };

    private async Task EigeneDatenAsync(
        Einsatz e,
        string stufe,
        Anonymisierungskontext k,
        IReadOnlyList<Teilnahme> teilnahmen,
        IReadOnlyList<Rettling> rettlinge,
        IReadOnlyList<Externe> externe,
        CancellationToken ct)
    {
        switch (stufe)
        {
            case Anonymisierungsstufen.Replay:
                await SpurenAsync(e, k, teilnahmen, ct);
                break;

            case Anonymisierungsstufen.Protokoll:
                foreach (var l in await dienst.Speicher.LogAsync(e.Id, ct))
                {
                    l.Anonymisieren(l.KontoId is { } id ? k.PseudonymVon(id) : null, LogdatenAnonymisieren(l.Daten, k, freitexte: false, partner: l.KontoId is null ? l.Art : null));
                }

                foreach (var n in await dienst.Speicher.NachrichtenAsync(e.Id, ct))
                {
                    n.Anonymisieren(k.PseudonymVon, k.Text);
                }

                // PO-09: Personen der Partner sind hier nicht bekannt und erhalten keinen Namen
                foreach (var n in await dienst.Speicher.VerbundnachrichtenAsync(e.Id, ct))
                {
                    n.Anonymisieren(n.KontoId is { } id ? k.PseudonymVon(id) : null, n.KontoId is null ? "–" : k.Text(n.Name), k.Text(n.Text));
                }

                foreach (var s in await dienst.Speicher.LesestaendeAsync(e.Id, ct))
                {
                    s.KontoErsetzen(k.PseudonymVon(s.KontoId));
                }

                e.MeldungErsetzen(k.Text);
                break;

            case Anonymisierungsstufen.Freitexte:
                foreach (var r in rettlinge)
                {
                    r.Anonymisieren();
                }

                var i = 0;
                foreach (var x in externe.OrderBy(x => x.Id))
                {
                    x.Anonymisieren(Anonymisierungskontext.ExterneBezeichnung(++i));
                }

                foreach (var n in await dienst.Speicher.NachrichtenAsync(e.Id, ct))
                {
                    n.TextEntfernen(Anonymisierungsauftrag.Entfernt);
                }

                foreach (var n in await dienst.Speicher.VerbundnachrichtenAsync(e.Id, ct))
                {
                    n.Anonymisieren(n.KontoId, n.Name, Anonymisierungsauftrag.Entfernt);
                }

                foreach (var l in await dienst.Speicher.LogAsync(e.Id, ct))
                {
                    l.Anonymisieren(l.KontoId, LogdatenAnonymisieren(l.Daten, k, freitexte: true));
                }

                // LO-20: Antworten des Einsatzfeedbacks entfallen, die Anfrage ist geschlossen
                foreach (var a in await dienst.Speicher.FeedbackantwortenAsync(e.Id, ct))
                {
                    dienst.Speicher.Entfernen(a);
                }

                (await dienst.Speicher.FeedbackanfrageAsync(e.Id, ct))?.FreitexteEntfernen(dienst.Jetzt);
                break;

            case Anonymisierungsstufen.Teilnahmen:
                foreach (var t in teilnahmen)
                {
                    t.StandortEntfernen();
                    t.VomKontoLoesen(k.PseudonymVon(t.KontoId));
                }

                e.KontenErsetzen(k.PseudonymVon);

                // LO-20: Feedback ohne Bezug zu Konten
                foreach (var a in await dienst.Speicher.FeedbackantwortenAsync(e.Id, ct))
                {
                    a.VomKontoLoesen();
                }

                (await dienst.Speicher.FeedbackanfrageAsync(e.Id, ct))?.VomKontoLoesen();
                break;

            case Anonymisierungsstufen.Aufzeichnung:
                await dienst.Speicher.AufzeichnungLoeschenAsync(e.Id, ct);
                e.AufzeichnungLoeschen();
                break;
        }
    }

    /// <summary>Spuren der Teilnehmenden auf Pseudonyme umschreiben, Spuren anderer Konten und letzte Standorte entfernen.</summary>
    private async Task SpurenAsync(Einsatz e, Anonymisierungskontext k, IReadOnlyList<Teilnahme> teilnahmen, CancellationToken ct)
    {
        var teilnehmende = teilnahmen.Select(t => t.KontoId).ToHashSet();
        var bezuege = (await dienst.Speicher.PersonenspurenAsync([e.Id], null, ct)).Select(p => p.Bezug).Distinct().ToList();
        foreach (var bezug in bezuege)
        {
            if (!Guid.TryParse(bezug, out var id))
            {
                await dienst.Speicher.PersonenspurErsetzenAsync(e.Id, bezug, null, ct);
                continue;
            }

            var pseudonym = k.PseudonymVon(id);
            if (pseudonym == id)
            {
                continue;
            }

            await dienst.Speicher.PersonenspurErsetzenAsync(e.Id, bezug, teilnehmende.Contains(id) ? pseudonym.ToString() : null, ct);
        }

        foreach (var t in teilnahmen)
        {
            t.StandortEntfernen();
        }
    }

    /// <summary>Personen der Partnerorganisationen in Einträgen ohne eigenes Konto (PO-08, PO-09): «von» und beim Kanal «name».</summary>
    private static bool Partnerperson(string schluessel, string? art) =>
        art is not null && (schluessel == "von" || (art == "jmsg" && schluessel == "name"));

    private static string? LogdatenAnonymisieren(string? json, Anonymisierungskontext k, bool freitexte, string? partner = null)
    {
        if (string.IsNullOrEmpty(json))
        {
            return json;
        }

        var daten = EinsatzDienst.Daten(json);
        if (daten.Count == 0)
        {
            // Nicht als Text-Wörterbuch lesbar: nichts Erkennbares behalten
            return null;
        }

        var neu = daten.ToDictionary(
            d => d.Key,
            d => freitexte
                ? Freitextschluessel.Contains(d.Key) && !string.IsNullOrEmpty(d.Value) ? Anonymisierungsauftrag.Entfernt : d.Value
                : Partnerperson(d.Key, partner) ? "–"
                : Guid.TryParse(d.Value, out var id) && k.IstKonto(id) ? k.PseudonymVon(id).ToString() : k.Text(d.Value));
        var text = JsonSerializer.Serialize(neu, JsonOptionen);
        return text.Length > Logeintrag.DatenMaxLaenge ? null : text;
    }
}

internal static class Anonymisierungshilfe
{
    public static async Task<Anonymisierungseinstellung> EinstellungAsync(EinsatzDienst dienst, CancellationToken ct) =>
        await dienst.Speicher.AnonymisierungAsync(ct) ?? Anonymisierungseinstellung.Standard();

    public static async Task<AnonymisierungDto> AlsDtoAsync(EinsatzDienst dienst, Anonymisierungseinstellung e, CancellationToken ct)
    {
        var typen = (await dienst.KonfigurationAsync(ct)).Einsatztypen;
        var stufen = e.Stufen.Select(s =>
        {
            var (einsatz, uebung) = Anonymisierungseinstellung.Vorgaben[s.Stufe];
            return new AnonymisierungsstufeDto(
                s.Stufe,
                Anonymisierungsstufen.IstEndgueltig(s.Stufe),
                s.Angeboten,
                einsatz,
                uebung,
                [.. s.Fristen.Select(f => new TypfristDto(f.TypId, f.Einsatz, f.Uebung))]);
        }).ToList();
        return new AnonymisierungDto(stufen, [.. typen.Select(t => new AnonymisierungstypDto(t.Id, t.Name, t.Farbe, t.Aktiv, e.Sichern(t.Id)))]);
    }

    public static Result PruefenAnzahl(int anzahl) =>
        anzahl is > 0 and <= 1000
            ? Result.Erfolg()
            : Fehler.Validierung("anonymisierung.anzahl", "Bitte 1 bis 1000 Einsätze wählen.");
}

// ---------- Einstellung (LO-07, LO-10, LO-23) ----------

/// <summary>Einstellung der Anonymisierung lesen; Recht «Anonymisieren».</summary>
public sealed record AnonymisierungAbfrage;

public sealed class AnonymisierungAbfrageHandler(EinsatzDienst dienst) : IHandler<AnonymisierungAbfrage, AnonymisierungDto>
{
    public async Task<Result<AnonymisierungDto>> Handle(AnonymisierungAbfrage anfrage, CancellationToken ct) =>
        await Anonymisierungshilfe.AlsDtoAsync(dienst, await Anonymisierungshilfe.EinstellungAsync(dienst, ct), ct);
}

/// <summary>Einstellung der Anonymisierung speichern; Recht «Anonymisieren».</summary>
public sealed record AnonymisierungSpeichernBefehl(Guid Akteur, AnonymisierungSpeichernDto Daten);

public sealed class AnonymisierungSpeichernHandler(EinsatzDienst dienst) : IHandler<AnonymisierungSpeichernBefehl, AnonymisierungDto>
{
    public async Task<Result<AnonymisierungDto>> Handle(AnonymisierungSpeichernBefehl anfrage, CancellationToken ct)
    {
        var einstellung = await dienst.Speicher.AnonymisierungAsync(ct);
        var neu = einstellung is null;
        einstellung ??= Anonymisierungseinstellung.Standard();
        var stufen = (anfrage.Daten.Stufen ?? []).Select(s => new Stufeneinstellung(
            s.Stufe,
            s.Angeboten,
            [.. (s.Fristen ?? []).Select(f => new Typfrist(f.TypId, f.Einsatz, f.Uebung))])).ToList();
        var ergebnis = einstellung.Setzen(stufen, anfrage.Daten.OhneSicherung ?? []);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        if (neu)
        {
            dienst.Speicher.Hinzufuegen(einstellung);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return await Anonymisierungshilfe.AlsDtoAsync(dienst, einstellung, ct);
    }
}

// ---------- Beendete Einsätze anonymisieren (LO-07, LO-08) ----------

/// <summary>Beendete Einsätze mit dem Stand der Anonymisierung; Recht «Anonymisieren».</summary>
public sealed record AnonymisierbareAbfrage(StatistikFilter Filter);

public sealed class AnonymisierbareAbfrageHandler(EinsatzDienst dienst) : IHandler<AnonymisierbareAbfrage, IReadOnlyList<AnonymisierbarerEinsatzDto>>
{
    public async Task<Result<IReadOnlyList<AnonymisierbarerEinsatzDto>>> Handle(AnonymisierbareAbfrage anfrage, CancellationToken ct)
    {
        var pruefung = anfrage.Filter.Pruefen();
        if (!pruefung.IstErfolg)
        {
            return pruefung.Fehler;
        }

        var einstellung = await Anonymisierungshilfe.EinstellungAsync(dienst, ct);
        return (await dienst.Speicher.BeendeteAsync(anfrage.Filter.Von, anfrage.Filter.Bis, ct))
            .Where(anfrage.Filter.Passt)
            .Select(e => new AnonymisierbarerEinsatzDto(
                e.Id,
                e.Typname,
                e.Typfarbe,
                e.Meldung,
                e.Alarmzeit,
                e.Beendet ?? e.Alarmzeit,
                Statistik.IstUebung(e),
                [.. Anonymisierungsstufen.Alle.Where(e.IstAnonymisiert)],
                Anonymisierer.Offen(e, einstellung)))
            .ToList();
    }
}

/// <summary>Stufen von Hand auf Einsätze anwenden (LO-08); Recht «Anonymisieren».</summary>
public sealed record AnonymisierenBefehl(Guid Akteur, AnonymisierenDto Daten);

public sealed class AnonymisierenHandler(EinsatzDienst dienst, Anonymisierer anonymisierer, IApplikationslog applog)
    : IHandler<AnonymisierenBefehl, AnonymisierungsergebnisDto>
{
    public async Task<Result<AnonymisierungsergebnisDto>> Handle(AnonymisierenBefehl anfrage, CancellationToken ct)
    {
        var einsaetze = (anfrage.Daten.Einsaetze ?? []).Distinct().ToList();
        var anzahl = Anonymisierungshilfe.PruefenAnzahl(einsaetze.Count);
        if (!anzahl.IstErfolg)
        {
            return anzahl.Fehler;
        }

        var gewuenscht = (anfrage.Daten.Stufen ?? []).ToHashSet();
        if (gewuenscht.Count == 0 || !gewuenscht.All(Anonymisierungsstufen.Alle.Contains))
        {
            return Fehler.Validierung("anonymisierung.stufe_ungueltig", "Bitte gültige Stufen wählen.");
        }

        var stufen = Anonymisierungsstufen.Alle.Where(gewuenscht.Contains).ToList();
        var einstellung = await Anonymisierungshilfe.EinstellungAsync(dienst, ct);
        var angewendet = 0;
        var fehler = new List<AnonymisierungsfehlerDto>();
        foreach (var id in einsaetze)
        {
            foreach (var stufe in stufen)
            {
                if (await dienst.Speicher.EinsatzAsync(id, ct) is { } e && !Anonymisierer.Anwendbar(e, stufe))
                {
                    // Ohne Aufzeichnung gibt es kein Replay: in der Mehrfachwahl überspringen
                    continue;
                }

                var r = await anonymisierer.AnwendenAsync(id, stufe, Anonymisierer.Manuell, null, einstellung, ct);
                if (!r.IstErfolg)
                {
                    fehler.Add(new AnonymisierungsfehlerDto(id, r.Fehler.Code));
                    break;
                }

                angewendet += r.Wert;
            }
        }

        if (angewendet > 0)
        {
            await applog.SchreibenAsync(Logstufe.Info, "anonymisierung", $"{angewendet} Stufen von Hand angewendet", anfrage.Akteur, ct);
        }

        return new AnonymisierungsergebnisDto(angewendet, fehler);
    }
}

/// <summary>Anonymisierte Anzeige aufheben (LO-08); Recht «Anonymisieren».</summary>
public sealed record AnzeigeAufhebenBefehl(Guid Akteur, AnzeigeAufhebenDto Daten);

public sealed class AnzeigeAufhebenHandler(EinsatzDienst dienst) : IHandler<AnzeigeAufhebenBefehl, AnonymisierungsergebnisDto>
{
    public async Task<Result<AnonymisierungsergebnisDto>> Handle(AnzeigeAufhebenBefehl anfrage, CancellationToken ct)
    {
        var einsaetze = (anfrage.Daten.Einsaetze ?? []).Distinct().ToList();
        var anzahl = Anonymisierungshilfe.PruefenAnzahl(einsaetze.Count);
        if (!anzahl.IstErfolg)
        {
            return anzahl.Fehler;
        }

        var aufgehoben = 0;
        var fehler = new List<AnonymisierungsfehlerDto>();
        foreach (var id in einsaetze)
        {
            if (await dienst.Speicher.EinsatzAsync(id, ct) is not { } e)
            {
                fehler.Add(new AnonymisierungsfehlerDto(id, EinsatzDienst.NichtGefunden.Code));
            }
            else if (e.AnzeigeAufheben())
            {
                dienst.Loggen(e.Id, anfrage.Akteur, "anonymisierung_aufgehoben");
                aufgehoben++;
            }
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return new AnonymisierungsergebnisDto(aufgehoben, fehler);
    }
}

// ---------- Automatisch nach Frist (LO-09, LO-10) ----------

/// <summary>
/// Wendet fällige Stufen nach den Fristen je Einsatztyp an (LO-09). Läuft über die Fälligkeiten, höchstens alle
/// <see cref="Anonymisierungseinstellung.Abstand"/> und mit wenigen Stufen je Lauf, damit eine Anfrage kurz bleibt.
/// </summary>
internal sealed class Anonymisierungslauf(EinsatzDienst dienst, Anonymisierer anonymisierer, IApplikationslog applog) : IFaelligkeit
{
    public const int StufenJeLauf = 20;

    public async Task AusfuehrenAsync(DateTimeOffset jetzt, CancellationToken ct)
    {
        var einstellung = await dienst.Speicher.AnonymisierungAsync(ct);
        if (einstellung is null)
        {
            // LO-10: Die Vorgaben gelten auch ohne gespeicherte Einstellung
            einstellung = Anonymisierungseinstellung.Standard();
            dienst.Speicher.Hinzufuegen(einstellung);
        }

        if (!einstellung.LaufBeginnen(jetzt))
        {
            return;
        }

        await dienst.Speicher.SpeichernAsync(ct);
        var angewendet = 0;
        foreach (var e in await dienst.Speicher.BeendeteAsync(null, null, ct))
        {
            if (angewendet >= StufenJeLauf)
            {
                break;
            }

            var uebung = Statistik.IstUebung(e);
            foreach (var stufe in Anonymisierer.Offen(e, einstellung))
            {
                if (einstellung.Frist(stufe, e.EinsatztypId, uebung) is not { } tage || e.Beendet is not { } ende || ende.AddDays(tage) > jetzt)
                {
                    continue;
                }

                var r = await anonymisierer.AnwendenAsync(e.Id, stufe, Anonymisierer.Automatisch, tage, einstellung, ct);
                if (!r.IstErfolg)
                {
                    // Nächster Lauf versucht es erneut; übrige Stufen dieses Einsatzes warten
                    await applog.SchreibenAsync(Logstufe.Warnung, "anonymisierung", $"Automatische Anonymisierung fehlgeschlagen: {r.Fehler.Code}", null, ct);
                    break;
                }

                angewendet += r.Wert;
            }
        }

        if (angewendet > 0)
        {
            await applog.SchreibenAsync(Logstufe.Info, "anonymisierung", $"{angewendet} Stufen automatisch angewendet", null, ct);
        }
    }
}

/// <summary>Fristen je aktivem Einsatztyp für die Datenschutzerklärung (RC-04).</summary>
internal sealed class Aufbewahrungsfristen(EinsatzDienst dienst) : IAufbewahrungsfristen
{
    public async Task<IReadOnlyList<Aufbewahrungsfrist>> FristenAsync(CancellationToken ct)
    {
        var einstellung = await Anonymisierungshilfe.EinstellungAsync(dienst, ct);
        var typen = (await dienst.KonfigurationAsync(ct)).Einsatztypen.Where(t => t.Aktiv);
        return [.. typen.SelectMany(t => Anonymisierungsstufen.Alle
            .Where(einstellung.Angeboten)
            .Select(s => new Aufbewahrungsfrist(t.Name, s, einstellung.Frist(s, t.Id, false), einstellung.Frist(s, t.Id, true))))];
    }
}
