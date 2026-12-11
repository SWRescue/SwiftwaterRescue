using System.Text.Json;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Gemeinsame Regeln des Einsatzes: Sichtbarkeit (EI-17), Leitung (EI-10), Aufgebot (EI-14, EI-15) und
/// eingeschaltete Funktionen (FU-02). Lädt alles, was ein Anwendungsfall zu einem Einsatz braucht.
/// </summary>
public sealed class EinsatzDienst(
    IEinsatzSpeicher speicher,
    IEinsatzkonfiguration konfiguration,
    IGruppenVerzeichnis gruppen,
    IMitgliederVerzeichnis mitglieder,
    IBerechtigungen berechtigungen,
    IRollenVerzeichnis rollen,
    IVerfuegbarkeitVerzeichnis verfuegbarkeit,
    IMeldungen meldungen,
    TimeProvider zeit,
    IEnumerable<IReviewquelle> reviewquellen)
{
    public const string FunktionNachrichten = "msg";
    public const string FunktionRettlinge = "res";
    public const string FunktionExterne = "ext";
    public const string FunktionOeffentlich = "pub";

    private static readonly JsonSerializerOptions JsonOptionen = new(JsonSerializerDefaults.Web);

    private EinsatzkonfigurationDto? _konfig;
    private IReadOnlyList<GruppeDto>? _gruppen;
    private IReadOnlyList<MitgliedKurz>? _mitglieder;

    public IEinsatzSpeicher Speicher => speicher;

    /// <summary>Tabellen anderer Module für das After Action Review.</summary>
    public IEnumerable<IReviewquelle> Reviewquellen => reviewquellen;

    public IMeldungen Meldungen => meldungen;

    public IVerfuegbarkeitVerzeichnis Verfuegbarkeit => verfuegbarkeit;

    public IEinsatzkonfiguration Einsatzkonfiguration => konfiguration;

    public DateTimeOffset Jetzt => zeit.GetUtcNow();

    public async Task<EinsatzkonfigurationDto> KonfigurationAsync(CancellationToken ct) => _konfig ??= await konfiguration.KonfigurationAsync(ct);

    /// <summary>Aktive Einsatzgruppen.</summary>
    public async Task<IReadOnlyList<GruppeDto>> GruppenAsync(CancellationToken ct) => _gruppen ??= [.. (await gruppen.GruppenAsync(ct)).Where(g => g.Aktiv)];

    /// <summary>Aktive Mitglieder der Organisation.</summary>
    public async Task<IReadOnlyList<MitgliedKurz>> MitgliederAsync(CancellationToken ct) =>
        _mitglieder ??= [.. (await mitglieder.ImMandantAsync(ct)).Where(m => m.Status == MitgliedStatus.Aktiv)];

    /// <summary>Namen aller Mitglieder, auch inaktiver (Auswertung).</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> AlleNamenAsync(CancellationToken ct) =>
        (await mitglieder.ImMandantAsync(ct)).GroupBy(m => m.KontoId).ToDictionary(g => g.Key, g => g.First().Name);

    /// <summary>Namen aller Mitglieder und Bezeichnungen der Pseudonyme des Einsatzes (LO-07).</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> NamenAsync(Guid einsatzId, IEnumerable<Teilnahme> teilnahmen, CancellationToken ct)
    {
        var namen = (await AlleNamenAsync(ct)).ToDictionary();
        foreach (var (id, bezeichnung) in Anonymisierungskontext.Bezeichnungen(einsatzId, teilnahmen))
        {
            namen.TryAdd(id, bezeichnung);
        }

        return namen;
    }

    public async Task<string> NameAsync(Guid kontoId, CancellationToken ct) =>
        (await mitglieder.ImMandantAsync(ct)).FirstOrDefault(m => m.KontoId == kontoId)?.Name ?? "?";

    public Task<Berechtigung> RechteAsync(Guid kontoId, CancellationToken ct) => berechtigungen.ImMandantAsync(kontoId, ct);

    public Task<Aufgebotsrecht> AufgebotsrechtAsync(Guid kontoId, CancellationToken ct) => rollen.AufgebotsrechtAsync(kontoId, ct);

    /// <summary>Beim Typ aufbietbare Gruppen: aktive ohne die ausgeschlossenen.</summary>
    public async Task<IReadOnlyList<GruppeDto>> AufbietbareGruppenAsync(EinsatztypDto? typ, CancellationToken ct) =>
        [.. (await GruppenAsync(ct)).Where(g => typ is null || !typ.GruppenAus.Contains(g.Id))];

    /// <summary>Aktive Mitglieder, die aufgeboten sind (Gruppe, Einzelperson oder alle aufbietbaren).</summary>
    public async Task<IReadOnlyList<Guid>> AufgeboteneAsync(Einsatz einsatz, EinsatztypDto? typ, Aufgebot? nur, CancellationToken ct)
    {
        var aktive = (await MitgliederAsync(ct)).Select(m => m.KontoId).ToHashSet();
        var alleGruppen = await GruppenAsync(ct);
        var aufbietbar = await AufbietbareGruppenAsync(typ, ct);
        var alle = nur?.Alle ?? einsatz.AlleAufgeboten;
        var gruppenIds = (nur?.Gruppen ?? einsatz.Gruppen).ToHashSet();
        var personen = nur?.Personen ?? einsatz.Personen;
        IEnumerable<Guid> ergebnis = alle
            ? alleGruppen.Count == 0 ? aktive : aufbietbar.SelectMany(g => g.Mitglieder)
            : alleGruppen.Where(g => gruppenIds.Contains(g.Id)).SelectMany(g => g.Mitglieder);
        return [.. ergebnis.Concat(personen).Where(aktive.Contains).Distinct()];
    }

    /// <summary>Gruppen, in denen das Konto Mitglied ist.</summary>
    public async Task<IReadOnlyList<Guid>> GruppenVonAsync(Guid kontoId, CancellationToken ct) =>
        [.. (await GruppenAsync(ct)).Where(g => g.Mitglieder.Contains(kontoId)).Select(g => g.Id)];

    /// <summary>Lädt einen Einsatz mit allem, was die Regeln brauchen; nicht sichtbare Einsätze gelten als nicht gefunden.</summary>
    public async Task<Result<EinsatzKontext>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        if (await speicher.EinsatzAsync(einsatzId, ct) is not { } einsatz)
        {
            return NichtGefunden;
        }

        var kontext = await KontextAsync(akteur, einsatz, ct);
        if (!await SichtbarAsync(kontext, ct))
        {
            return NichtGefunden;
        }

        return kontext;
    }

    /// <summary>
    /// Öffentliche Ansicht (OE-01): Link zum Token mit dem Einsatz ohne Person (Leitung und Teilnahme aus); leer bei
    /// ungültigem Token. Der Einsatz fehlt bei vorbereiteten Planungen vor dem Start (OE-05).
    /// </summary>
    public async Task<(OeffentlicherLink Link, EinsatzKontext? Kontext)?> OeffentlichLadenAsync(string token, CancellationToken ct)
    {
        if (!OeffentlicherLink.FormGueltig(token) || await speicher.OeffentlicherLinkAsync(OeffentlicherLink.Hash(token), ct) is not { } link)
        {
            return null;
        }

        if (link.EinsatzId is not { } id)
        {
            return (link, null);
        }

        if (await speicher.EinsatzAsync(id, ct) is not { } einsatz)
        {
            return null;
        }

        var k = await KontextAsync(Guid.Empty, einsatz, ct);
        return k.FunktionAn(FunktionOeffentlich) ? (link, k) : null;
    }

    internal async Task<EinsatzKontext> KontextAsync(Guid akteur, Einsatz einsatz, CancellationToken ct)
    {
        var typ = await konfiguration.EinsatztypAsync(einsatz.EinsatztypId, ct);
        var konfig = await KonfigurationAsync(ct);
        var teilnahmen = await speicher.TeilnahmenAsync([einsatz.Id], ct);
        var rechte = akteur == Guid.Empty ? new Berechtigung(false, false, false, new HashSet<string>()) : await RechteAsync(akteur, ct);
        var meineGruppen = akteur == Guid.Empty ? [] : await GruppenVonAsync(akteur, ct);
        return new EinsatzKontext(akteur, einsatz, typ, konfig, teilnahmen, rechte, meineGruppen);
    }

    /// <summary>EI-17: aufgeboten, beteiligt, Beitritt für alle, Typ für alle zugelassenen Gruppen sichtbar oder «Jeden Einsatz leiten».</summary>
    public async Task<bool> SichtbarAsync(EinsatzKontext k, CancellationToken ct)
    {
        if (k.Einsatz.GestartetVon == k.Akteur || k.Teilnahmen.Any(t => t.KontoId == k.Akteur) || k.Einsatz.BeitrittFuerAlle
            || k.Einsatz.Uebungsleitung.Contains(k.Akteur)
            || k.Rechte.Rechte.Contains(Rechte.JedenEinsatzLeiten))
        {
            return true;
        }

        if ((await GruppenAsync(ct)).Count == 0 || k.Einsatz.IstAufgeboten(k.Akteur, k.MeineGruppen))
        {
            return true;
        }

        if (k.Einsatz.AlleAufgeboten || k.Typ is { FuerAlleSichtbar: true })
        {
            var aufbietbar = (await AufbietbareGruppenAsync(k.Typ, ct)).Select(g => g.Id);
            return aufbietbar.Any(k.MeineGruppen.Contains);
        }

        return false;
    }

    /// <summary>Wirft einen Fehler, wenn die Funktion beim Typ ausgeschaltet ist (FU-02).</summary>
    public static Result FunktionPruefen(EinsatzKontext k, string funktion) =>
        k.FunktionAn(funktion) ? Result.Erfolg() : Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");

    /// <summary>
    /// Einsatzlog mit den Nachrichten im Volltext (LO-01): Nachrichten erscheinen als Art «nachricht» mit negativer
    /// Kennung, nach Zeit eingereiht. Gelesen wird jedes Mal aus den Nachrichten, damit Anonymisieren und Entfernen
    /// der Inhalte auch im Log gelten.
    /// </summary>
    public async Task<List<EinsatzlogDto>> LogMitNachrichtenAsync(Guid einsatzId, IReadOnlyDictionary<Guid, string> namen, string? unbekannt, CancellationToken ct)
    {
        var log = (await speicher.LogAsync(einsatzId, ct)).OrderBy(l => l.Id)
            .Select(l => new EinsatzlogDto(l.Id, l.Zeit, l.KontoId, l.KontoId is { } id ? namen.GetValueOrDefault(id, unbekannt!) : Von(l.Daten), l.Art, Daten(l.Daten)))
            .ToList();
        var nachrichten = (await speicher.NachrichtenAsync(einsatzId, ct)).OrderBy(n => n.Zeit).ThenBy(n => n.Id).ToList();
        if (nachrichten.Count == 0)
        {
            return log;
        }

        var eintraege = nachrichten.Select((n, i) => new EinsatzlogDto(
            -(i + 1),
            n.Zeit,
            n.KontoId,
            namen.GetValueOrDefault(n.KontoId, unbekannt!),
            "nachricht",
            new Dictionary<string, string>
            {
                ["text"] = n.Text,
                ["an"] = string.Join(", ", n.Empfaenger.Select(e => namen.GetValueOrDefault(e, "?")).Order(StringComparer.CurrentCulture)),
            }));
        return [.. log.Concat(eintraege).OrderBy(l => l.Zeit).ThenBy(l => l.Id < 0 ? 1 : 0).ThenBy(l => Math.Abs(l.Id))];
    }

    public void Loggen(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten = null) =>
        speicher.Hinzufuegen(Logeintrag.Schreiben(einsatzId, Jetzt, kontoId, art, daten is null or { Count: 0 } ? null : JsonSerializer.Serialize(daten, JsonOptionen)));

    /// <summary>Person einer Partnerorganisation («Name (Organisation)») bei Einträgen ohne eigenes Konto (PO-08).</summary>
    public static string? Von(string? json) => json is not null && json.Contains("\"von\"", StringComparison.Ordinal) ? Daten(json).GetValueOrDefault("von") : null;

    public static IReadOnlyDictionary<string, string> Daten(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptionen) ?? [];
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>();
        }
    }

    /// <summary>Meldung an die Teilnehmenden ausser dem Akteur, mit Push gemäss Stufe.</summary>
    public async Task MeldenAsync(IReadOnlyCollection<Guid> konten, MeldungDto meldung, CancellationToken ct)
    {
        if (konten.Count > 0)
        {
            await meldungen.SendenAsync(konten, meldung, meldung.Stufe != "Keine", ct);
        }
    }

    public static readonly Fehler NichtGefunden = Fehler.NichtGefunden("einsatz.nicht_gefunden", "Diesen Einsatz gibt es nicht.");

    public static readonly Fehler KeineLeitung = Fehler.Verboten("einsatz.keine_leitung", "Nur die Einsatzleitung darf das.");

    public static readonly Fehler KeineTeilnahme = Fehler.Verboten("einsatz.keine_teilnahme", "Nur wer teilnimmt, darf das.");
}

/// <summary>Ein Einsatz mit Typ, Konfiguration, Teilnahmen und den Rechten der handelnden Person.</summary>
public sealed class EinsatzKontext(
    Guid akteur,
    Einsatz einsatz,
    EinsatztypDto? typ,
    EinsatzkonfigurationDto konfig,
    IReadOnlyList<Teilnahme> teilnahmen,
    Berechtigung rechte,
    IReadOnlyList<Guid> meineGruppen)
{
    public Guid Akteur => akteur;

    public Einsatz Einsatz => einsatz;

    public EinsatztypDto? Typ => typ;

    public EinsatzkonfigurationDto Konfig => konfig;

    public IReadOnlyList<Teilnahme> Teilnahmen => teilnahmen;

    public Berechtigung Rechte => rechte;

    public IReadOnlyList<Guid> MeineGruppen => meineGruppen;

    /// <summary>Eigene Teilnahme (auch ausgetreten) oder null.</summary>
    public Teilnahme? Ich => teilnahmen.FirstOrDefault(t => t.KontoId == akteur);

    public bool Teilnehmend => Ich is { Aktiv: true } && einsatz.Laeuft;

    public IReadOnlyList<Teilnahme> Aktive => [.. teilnahmen.Where(t => t.Aktiv)];

    /// <summary>Eingeschaltete Funktionen; ohne Typ (gelöscht und nicht mehr lesbar) alle.</summary>
    public IReadOnlyList<string> Funktionen => [.. konfig.Funktionen.Where(f => typ?.FunktionenAus.Contains(f) != true)];

    public bool FunktionAn(string funktion) => Funktionen.Contains(funktion);

    /// <summary>
    /// EI-10: Leitung nur mit Teilnahme, über Spezialrolle, Einrückoption, Recht oder als Ersteller. Ausnahme ist die
    /// Übungsleitung einer gestarteten Planung (UE-04).
    /// </summary>
    public bool IstLeitung(Guid kontoId)
    {
        if (einsatz.Laeuft && einsatz.Uebungsleitung.Contains(kontoId))
        {
            return true;
        }

        if (!einsatz.Laeuft || teilnahmen.FirstOrDefault(t => t.KontoId == kontoId && t.Aktiv) is not { } t)
        {
            return false;
        }

        return kontoId == einsatz.GestartetVon
            || konfig.Spezialrollen.Any(r => r.Id == t.SpezialrolleId && r.Leitung)
            || konfig.Einrueckoptionen.Any(o => o.Id == t.EinrueckoptionId && o.Leitungsrechte)
            || (kontoId == akteur && rechte.Rechte.Contains(Swiftwater.Identitaet.Contracts.Rechte.JedenEinsatzLeiten));
    }

    public bool Leitung => IstLeitung(akteur);

    /// <summary>NA-02: Leitung immer, sonst Spezialrolle mit Senderecht bzw. Einstellung für Personen ohne Rolle.</summary>
    public bool DarfNachrichtenSenden
    {
        get
        {
            if (einsatz.Laeuft && einsatz.Uebungsleitung.Contains(akteur))
            {
                return true;
            }

            if (!Teilnehmend)
            {
                return false;
            }

            if (Leitung)
            {
                return true;
            }

            return Ich!.SpezialrolleId is { } rolle
                ? konfig.Spezialrollen.Any(r => r.Id == rolle && r.NachrichtenSenden)
                : konfig.Einstellungen.NachrichtenOhneRolle;
        }
    }

    /// <summary>NA-01, NA-03: Teilnehmende (auch ausgetretene) und, falls eingestellt, alle, die den Einsatz sehen.</summary>
    public bool DarfNachrichtenLesen => Ich is not null || einsatz.Uebungsleitung.Contains(akteur) || konfig.Einstellungen.AlleNachrichtenLesen;
}
