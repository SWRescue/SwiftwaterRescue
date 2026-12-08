using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>
/// Ein Einsatz von Alarm bis Ende (EI-01): Typ, Alarmmeldung, Alarmzeit und das Aufgebot (EI-14). Name, Farbe und
/// Kategorie des Typs werden beim Start übernommen, damit spätere Änderungen am Typ den Einsatz nicht verändern.
/// </summary>
public sealed class Einsatz : Entity<Guid>, IMandantGebunden
{
    public const int MeldungMaxLaenge = 500;

    private readonly List<Guid> _gruppen = [];
    private readonly List<Guid> _personen = [];
    private readonly List<Guid> _uebungsleitung = [];
    private readonly List<string> _anonymisiert = [];

    private Einsatz(Guid id)
        : base(id)
    {
        Typname = string.Empty;
        Typfarbe = string.Empty;
        Kategorie = string.Empty;
        Meldung = string.Empty;
    }

    // Für EF Core
    private Einsatz()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatztypId { get; private set; }

    public string Typname { get; private set; }

    public string Typfarbe { get; private set; }

    /// <summary>Kategorie des Typs beim Start: Primaer, Sekundaer oder FreiesEreignis (EI-29, EI-32).</summary>
    public string Kategorie { get; private set; }

    public string Meldung { get; private set; }

    /// <summary>Zeitpunkt des Alarmeingangs, beim Start übersteuerbar (EI-02).</summary>
    public DateTimeOffset Alarmzeit { get; private set; }

    public DateTimeOffset Gestartet { get; private set; }

    public Guid GestartetVon { get; private set; }

    public DateTimeOffset? Beendet { get; private set; }

    public Guid? BeendetVon { get; private set; }

    /// <summary>Beendeter Einsatz, auf den sich ein Folgeeinsatz bezieht (EI-28).</summary>
    public Guid? BezugId { get; private set; }

    /// <summary>Alle aufbietbaren Personen sind aufgeboten (bzw. die Organisation hat keine Einsatzgruppen).</summary>
    public bool AlleAufgeboten { get; private set; }

    /// <summary>Die Einsatzleitung erlaubt allen den Beitritt, ohne Alarm (EI-17).</summary>
    public bool BeitrittFuerAlle { get; private set; }

    public IReadOnlyList<Guid> Gruppen => _gruppen;

    public IReadOnlyList<Guid> Personen => _personen;

    /// <summary>Übungsleitung einer gestarteten Planung: Rechte der Einsatzleitung ohne Teilnahme, kein Alarm (UE-04).</summary>
    public IReadOnlyList<Guid> Uebungsleitung => _uebungsleitung;

    /// <summary>Vorbereitete Planung, aus der der Einsatz gestartet wurde (UE-01, EI-33).</summary>
    public Guid? PlanungId { get; private set; }

    public bool Laeuft => Beendet is null;

    /// <summary>Zustand der Aufzeichnung (AR-02): Aus, Laeuft oder Pausiert.</summary>
    public string Aufzeichnung { get; private set; } = Aufzeichnungszustand.Aus;

    /// <summary>Es gibt Aufzeichnungsdaten, also ein Replay (AR-04).</summary>
    public bool Aufgezeichnet { get; private set; }

    public bool ZeichnetAuf => Aufzeichnung == Aufzeichnungszustand.Laeuft;

    /// <summary>Erledigte Stufen der Anonymisierung (LO-07), siehe <see cref="Anonymisierungsstufen"/>.</summary>
    public IReadOnlyList<string> Anonymisiert => _anonymisiert;

    /// <summary>
    /// Für Einsatzkräfte gilt der Einsatz als anonymisiert (LO-16): ab der ersten Stufe ausser «Aufzeichnung löschen».
    /// </summary>
    public bool FuerEinsatzkraefteAnonym => _anonymisiert.Any(s => s != Anonymisierungsstufen.Aufzeichnung);

    public bool IstAnonymisiert(string stufe) => _anonymisiert.Contains(stufe);

    /// <summary>Stufe als erledigt vermerken; nur bei beendeten Einsätzen.</summary>
    public Result StufeVermerken(string stufe)
    {
        if (Laeuft)
        {
            return Fehler.Konflikt("anonymisierung.einsatz_laeuft", "Nur beendete Einsätze lassen sich anonymisieren.");
        }

        if (!Anonymisierungsstufen.Alle.Contains(stufe))
        {
            return Fehler.Validierung("anonymisierung.stufe_ungueltig", "Unbekannte Stufe der Anonymisierung.");
        }

        if (!_anonymisiert.Contains(stufe))
        {
            _anonymisiert.Add(stufe);
        }

        return Result.Erfolg();
    }

    /// <summary>Die umkehrbare Stufe «Anzeige anonymisieren» aufheben (LO-08); liefert, ob sie gesetzt war.</summary>
    public bool AnzeigeAufheben() => _anonymisiert.Remove(Anonymisierungsstufen.Anzeige);

    /// <summary>Konten in den Angaben des Einsatzes durch Pseudonyme ersetzen (Stufe «Teilnahmen vom Konto lösen»).</summary>
    public void KontenErsetzen(Func<Guid, Guid> pseudonym)
    {
        ArgumentNullException.ThrowIfNull(pseudonym);
        GestartetVon = pseudonym(GestartetVon);
        BeendetVon = BeendetVon is { } b ? pseudonym(b) : null;
        Ersetzen(_personen, pseudonym);
        Ersetzen(_uebungsleitung, pseudonym);
    }

    /// <summary>Namen in der Meldung ersetzen (Stufe «Einsatzprotokoll pseudonymisieren»).</summary>
    public void MeldungErsetzen(Func<string, string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var neu = text(Meldung);
        Meldung = neu.Length > MeldungMaxLaenge ? neu[..MeldungMaxLaenge] : neu;
    }

    private static void Ersetzen(List<Guid> liste, Func<Guid, Guid> pseudonym)
    {
        var neu = liste.Select(pseudonym).Distinct().ToList();
        liste.Clear();
        liste.AddRange(neu);
    }

    public static Result<Einsatz> Starten(EinsatzStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        var meldung = Pruefen.Pflicht(start.Meldung, MeldungMaxLaenge);
        if (meldung is null)
        {
            return Fehler.Validierung("einsatz.meldung_ungueltig", $"Die Meldung ist Pflicht und höchstens {MeldungMaxLaenge} Zeichen lang.");
        }

        var alarmzeit = start.Alarmzeit ?? start.Jetzt;
        if (alarmzeit > start.Jetzt.AddMinutes(1) || alarmzeit < start.Jetzt.AddHours(-24))
        {
            return Fehler.Validierung("einsatz.alarmzeit_ungueltig", "Die Alarmzeit liegt höchstens 24 Stunden zurück und nicht in der Zukunft.");
        }

        var einsatz = new Einsatz(Guid.CreateVersion7())
        {
            EinsatztypId = start.EinsatztypId,
            Typname = start.Typname,
            Typfarbe = start.Typfarbe,
            Kategorie = start.Kategorie,
            Meldung = meldung,
            Alarmzeit = alarmzeit,
            Gestartet = start.Jetzt,
            GestartetVon = start.Von,
            BezugId = start.BezugId,
            AlleAufgeboten = start.Alle,
            PlanungId = start.PlanungId,
            Aufzeichnung = start.Aufzeichnen ? Aufzeichnungszustand.Laeuft : Aufzeichnungszustand.Aus,
            Aufgezeichnet = start.Aufzeichnen,
        };
        einsatz._gruppen.AddRange(start.Gruppen.Distinct());
        einsatz._personen.AddRange(start.Personen.Distinct());
        einsatz._uebungsleitung.AddRange((start.Uebungsleitung ?? []).Distinct());
        return einsatz;
    }

    /// <summary>Weitere Gruppen, Personen oder alle aufbieten (EI-18); liefert nur das Neue.</summary>
    public Result<Aufgebot> Nachbieten(IEnumerable<Guid> gruppen, IEnumerable<Guid> personen, bool alle)
    {
        if (!Laeuft)
        {
            return BeendetFehler();
        }

        var neueGruppen = gruppen.Distinct().Where(g => !_gruppen.Contains(g)).ToList();
        var neuePersonen = personen.Distinct().Where(p => !_personen.Contains(p)).ToList();
        var neuAlle = alle && !AlleAufgeboten;
        _gruppen.AddRange(neueGruppen);
        _personen.AddRange(neuePersonen);
        AlleAufgeboten |= alle;
        return new Aufgebot(neueGruppen, neuePersonen, neuAlle);
    }

    public Result BeitrittErlauben(bool erlaubt)
    {
        if (!Laeuft)
        {
            return BeendetFehler();
        }

        BeitrittFuerAlle = erlaubt;
        return Result.Erfolg();
    }

    public Result Beenden(Guid von, DateTimeOffset jetzt)
    {
        if (!Laeuft)
        {
            return BeendetFehler();
        }

        Beendet = jetzt;
        BeendetVon = von;
        Aufzeichnung = Aufzeichnungszustand.Aus;
        return Result.Erfolg();
    }

    /// <summary>
    /// Aufzeichnung steuern (AR-02): «start» aus Aus, «pause» aus Laeuft, «fortsetzen» aus Pausiert, «stopp» aus
    /// Laeuft oder Pausiert. Nach «stopp» kann sie wieder gestartet werden.
    /// </summary>
    public Result AufzeichnungSteuern(string aktion)
    {
        if (!Laeuft)
        {
            return BeendetFehler();
        }

        var neu = (aktion, Aufzeichnung) switch
        {
            (Aufzeichnungsaktion.Start, Aufzeichnungszustand.Aus) => Aufzeichnungszustand.Laeuft,
            (Aufzeichnungsaktion.Pause, Aufzeichnungszustand.Laeuft) => Aufzeichnungszustand.Pausiert,
            (Aufzeichnungsaktion.Fortsetzen, Aufzeichnungszustand.Pausiert) => Aufzeichnungszustand.Laeuft,
            (Aufzeichnungsaktion.Stopp, Aufzeichnungszustand.Laeuft or Aufzeichnungszustand.Pausiert) => Aufzeichnungszustand.Aus,
            _ => null,
        };
        if (neu is null)
        {
            return Aufzeichnungsaktion.Alle.Contains(aktion)
                ? Fehler.Konflikt("einsatz.aufzeichnung_zustand", "Das geht im aktuellen Zustand der Aufzeichnung nicht.")
                : Fehler.Validierung("einsatz.aufzeichnung_aktion", "Unbekannte Aktion.");
        }

        Aufzeichnung = neu;
        Aufgezeichnet = true;
        return Result.Erfolg();
    }

    /// <summary>Aufzeichnung löschen (AR-05): beendet auch eine laufende; Log und übrige Daten bleiben.</summary>
    public void AufzeichnungLoeschen()
    {
        Aufzeichnung = Aufzeichnungszustand.Aus;
        Aufgezeichnet = false;
    }

    /// <summary>Ist die Person ausdrücklich aufgeboten (Gruppe oder Einzelperson)? «Alle» prüft der Aufrufer über die aufbietbaren Gruppen.</summary>
    public bool IstAufgeboten(Guid kontoId, IReadOnlyCollection<Guid> gruppenDerPerson) =>
        _personen.Contains(kontoId) || _gruppen.Any(gruppenDerPerson.Contains);

    public static Fehler BeendetFehler() => Fehler.Konflikt("einsatz.beendet", "Der Einsatz ist beendet.");
}

/// <summary>Angaben zum Start eines Einsatzes.</summary>
public sealed record EinsatzStart(
    Guid EinsatztypId,
    string Typname,
    string Typfarbe,
    string Kategorie,
    string? Meldung,
    DateTimeOffset? Alarmzeit,
    DateTimeOffset Jetzt,
    Guid Von,
    IReadOnlyCollection<Guid> Gruppen,
    IReadOnlyCollection<Guid> Personen,
    bool Alle,
    Guid? BezugId,
    IReadOnlyCollection<Guid>? Uebungsleitung = null,
    Guid? PlanungId = null,
    bool Aufzeichnen = false);

/// <summary>Neu aufgebotene Gruppen und Personen.</summary>
public sealed record Aufgebot(IReadOnlyList<Guid> Gruppen, IReadOnlyList<Guid> Personen, bool Alle)
{
    public bool Leer => Gruppen.Count == 0 && Personen.Count == 0 && !Alle;
}
