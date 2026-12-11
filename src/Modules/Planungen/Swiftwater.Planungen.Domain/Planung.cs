using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Domain;

/// <summary>Angaben einer Planung aus dem Formular der Verwaltung.</summary>
public sealed record PlanungDaten(
    string? Titel,
    string? Meldung,
    Guid EinsatztypId,
    IReadOnlyList<Guid> Uebungsleitung,
    IReadOnlyList<Guid> Gruppen,
    IReadOnlyList<Guid> Personen,
    bool Alle,
    bool ImPlan,
    DateTimeOffset? Beginn,
    DateTimeOffset? Ende,
    string? Ort,
    string? Angaben,
    bool AnmeldungAn,
    bool AnmeldungFuerAlle,
    IReadOnlyList<Guid> AnmeldungGruppen,
    DateTimeOffset? Anmeldeschluss,
    bool AngemeldeteAufbieten,
    IReadOnlyList<PlanungPartner>? Partner = null);

/// <summary>Gemeinsame Übung (PO-10): aufgebotene Gruppen und Übungsleitung einer Partnerorganisation (Kennungen beim Partner).</summary>
public sealed record PlanungPartner(Guid PartnerId, IReadOnlyList<Guid> Gruppen, IReadOnlyList<Guid> Leitung);

/// <summary>
/// Vorbereitete Übung bzw. geplanter Einsatz (UE-01, UE-07 bis UE-09, EI-33): Titel, Aufgebotsmeldung, Übungsleitung,
/// Aufgebot, Übungsplan und Anmeldung. Nach dem Start gesperrt; nach dem Ende des Einsatzes zurücksetzbar.
/// </summary>
public sealed class Planung : Entity<Guid>, IMandantGebunden
{
    public const int TitelMax = 100;
    public const int MeldungMax = 500;
    public const int OrtMax = 200;
    public const int AngabenMax = 2000;
    public const int LeitungMax = 20;
    public const int PartnerMax = 20;

    private readonly List<Guid> _uebungsleitung = [];
    private readonly List<Guid> _gruppen = [];
    private readonly List<Guid> _personen = [];
    private readonly List<Guid> _anmeldungGruppen = [];
    private List<PlanungPartner> _partner = [];

    private Planung(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Planung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Titel { get; private set; } = string.Empty;

    public string Meldung { get; private set; } = string.Empty;

    public Guid EinsatztypId { get; private set; }

    public IReadOnlyList<Guid> Uebungsleitung => _uebungsleitung;

    public IReadOnlyList<Guid> Gruppen => _gruppen;

    public IReadOnlyList<Guid> Personen => _personen;

    /// <summary>Alle beim Typ aufbietbaren Gruppen.</summary>
    public bool Alle { get; private set; }

    /// <summary>Erscheint im Übungsplan (UE-07).</summary>
    public bool ImPlan { get; private set; }

    public DateTimeOffset? Beginn { get; private set; }

    public DateTimeOffset? Ende { get; private set; }

    public string? Ort { get; private set; }

    public string? Angaben { get; private set; }

    /// <summary>Anmeldung eingeschaltet (UE-08).</summary>
    public bool AnmeldungAn { get; private set; }

    /// <summary>Alle dürfen sich anmelden; sonst nur Mitglieder von <see cref="AnmeldungGruppen"/>.</summary>
    public bool AnmeldungFuerAlle { get; private set; } = true;

    public IReadOnlyList<Guid> AnmeldungGruppen => _anmeldungGruppen;

    /// <summary>Partnerorganisationen der gemeinsamen Übung (PO-10).</summary>
    public IReadOnlyList<PlanungPartner> Partner => _partner;

    /// <summary>Leer = bis zum Start.</summary>
    public DateTimeOffset? Anmeldeschluss { get; private set; }

    /// <summary>Beim Start die Angemeldeten alarmieren (UE-09).</summary>
    public bool AngemeldeteAufbieten { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public Guid ErstelltVon { get; private set; }

    /// <summary>Einsatz der letzten Durchführung; leer = nicht gestartet.</summary>
    public Guid? EinsatzId { get; private set; }

    public DateTimeOffset? Gestartet { get; private set; }

    public Guid? GestartetVon { get; private set; }

    public bool IstGestartet => EinsatzId is not null;

    public static Result<Planung> Neu(PlanungDaten daten, Guid von, DateTimeOffset jetzt)
    {
        var p = new Planung(Guid.CreateVersion7()) { Erstellt = jetzt, ErstelltVon = von };
        var r = p.Uebernehmen(daten);
        return r.IstErfolg ? p : r.Fehler!;
    }

    public Result Aendern(PlanungDaten daten) => IstGestartet ? GestartetFehler() : Uebernehmen(daten);

    /// <summary>Kopie ohne Durchführung und Anmeldungen, im Übungsplan ausgeblendet (UE-06, UE-09).</summary>
    public Planung Kopieren(Guid von, DateTimeOffset jetzt)
    {
        var titel = Titel + " (Kopie)";
        var kopie = new Planung(Guid.CreateVersion7())
        {
            Titel = titel.Length > TitelMax ? Titel : titel,
            Meldung = Meldung,
            EinsatztypId = EinsatztypId,
            Alle = Alle,
            ImPlan = false,
            Beginn = Beginn,
            Ende = Ende,
            Ort = Ort,
            Angaben = Angaben,
            AnmeldungAn = AnmeldungAn,
            AnmeldungFuerAlle = AnmeldungFuerAlle,
            Anmeldeschluss = Anmeldeschluss,
            AngemeldeteAufbieten = AngemeldeteAufbieten,
            Erstellt = jetzt,
            ErstelltVon = von,
        };
        kopie._uebungsleitung.AddRange(_uebungsleitung);
        kopie._gruppen.AddRange(_gruppen);
        kopie._personen.AddRange(_personen);
        kopie._anmeldungGruppen.AddRange(_anmeldungGruppen);
        kopie._partner = [.. _partner];
        return kopie;
    }

    public Result Starten(Guid einsatzId, Guid von, DateTimeOffset jetzt)
    {
        if (IstGestartet)
        {
            return GestartetFehler();
        }

        EinsatzId = einsatzId;
        Gestartet = jetzt;
        GestartetVon = von;
        return Result.Erfolg();
    }

    /// <summary>Nach dem Ende des Einsatzes wieder vorbereitet (UE-06); der Einsatz mit Log bleibt.</summary>
    public Result Zuruecksetzen(bool einsatzLaeuft)
    {
        if (!IstGestartet)
        {
            return Fehler.Konflikt("planungen.nicht_gestartet", "Die Planung ist nicht gestartet.");
        }

        if (einsatzLaeuft)
        {
            return Fehler.Konflikt("planungen.laeuft", "Der Einsatz läuft noch.");
        }

        EinsatzId = null;
        Gestartet = null;
        GestartetVon = null;
        return Result.Erfolg();
    }

    /// <summary>Darf sich die Person anmelden (Gruppen der Person)?</summary>
    public bool DarfAnmelden(IReadOnlyCollection<Guid> gruppenDerPerson) =>
        AnmeldungFuerAlle || _anmeldungGruppen.Any(gruppenDerPerson.Contains);

    /// <summary>Anmeldung offen: eingeschaltet, im Plan, nicht gestartet und vor dem Schluss (UE-08).</summary>
    public bool AnmeldungOffen(DateTimeOffset jetzt) =>
        AnmeldungAn && ImPlan && !IstGestartet && (Anmeldeschluss is null || jetzt < Anmeldeschluss);

    /// <summary>Im Übungsplan sichtbar: nie gestartete bis 12 Stunden nach dem Ende (bzw. Beginn) (UE-07).</summary>
    public bool SichtbarImPlan(DateTimeOffset jetzt) =>
        ImPlan && Beginn is { } b && (IstGestartet || (Ende ?? b).AddHours(12) > jetzt);

    /// <summary>Person aus Übungsleitung und Aufgebot nehmen (Konto gelöscht).</summary>
    public void PersonEntfernen(Guid kontoId)
    {
        _uebungsleitung.Remove(kontoId);
        _personen.Remove(kontoId);
    }

    public void GruppeEntfernen(Guid gruppeId)
    {
        _gruppen.Remove(gruppeId);
        _anmeldungGruppen.Remove(gruppeId);
    }

    public static Fehler GestartetFehler() => Fehler.Konflikt("planungen.gestartet", "Gestartete Planungen sind gesperrt; kopieren oder nach dem Ende zurücksetzen.");

    private Result Uebernehmen(PlanungDaten d)
    {
        var titel = d.Titel?.Trim();
        if (string.IsNullOrEmpty(titel) || titel.Length > TitelMax)
        {
            return Fehler.Validierung("planungen.titel", $"Titel: 1 bis {TitelMax} Zeichen.");
        }

        var meldung = d.Meldung?.Trim();
        if (string.IsNullOrEmpty(meldung) || meldung.Length > MeldungMax)
        {
            return Fehler.Validierung("planungen.meldung", $"Aufgebotsmeldung: 1 bis {MeldungMax} Zeichen.");
        }

        var leitung = d.Uebungsleitung.Distinct().ToList();
        if (leitung.Count is 0 or > LeitungMax)
        {
            return Fehler.Validierung("planungen.leitung", $"Übungsleitung: 1 bis {LeitungMax} Personen.");
        }

        var partner = (d.Partner ?? [])
            .Select(p => new PlanungPartner(p.PartnerId, [.. p.Gruppen.Distinct()], [.. p.Leitung.Distinct()]))
            .Where(p => p.Gruppen.Count > 0 || p.Leitung.Count > 0)
            .ToList();
        if (partner.Count > PartnerMax || partner.Select(p => p.PartnerId).Distinct().Count() != partner.Count || partner.Any(p => p.Leitung.Count > LeitungMax || p.Gruppen.Count > 200))
        {
            return Fehler.Validierung("planungen.partner", "Ungültige Auswahl der Partnerorganisationen.");
        }

        if (!d.Alle && d.Gruppen.Count == 0 && d.Personen.Count == 0 && !(d.AnmeldungAn && d.AngemeldeteAufbieten) && !partner.Any(p => p.Gruppen.Count > 0))
        {
            return Fehler.Validierung("planungen.aufgebot", "Bitte Einsatzgruppen, Personen oder alle aufbieten.");
        }

        var ort = d.Ort?.Trim();
        var angaben = d.Angaben?.Trim();
        if (ort?.Length > OrtMax || angaben?.Length > AngabenMax)
        {
            return Fehler.Validierung("planungen.angaben", $"Ort höchstens {OrtMax}, Angaben höchstens {AngabenMax} Zeichen.");
        }

        if (d.Ende is { } e && (d.Beginn is not { } b0 || e <= b0))
        {
            return Fehler.Validierung("planungen.ende", "Das Ende liegt nach dem Beginn.");
        }

        if (d.ImPlan && d.Beginn is null)
        {
            return Fehler.Validierung("planungen.beginn", "Der Übungsplan braucht einen Beginn.");
        }

        if (d.AnmeldungAn)
        {
            if (!d.ImPlan)
            {
                return Fehler.Validierung("planungen.anmeldung_ohne_plan", "Die Anmeldung braucht den Übungsplan mit Beginn.");
            }

            if (d.Anmeldeschluss is { } s && s > d.Beginn)
            {
                return Fehler.Validierung("planungen.anmeldeschluss", "Der Anmeldeschluss liegt vor dem Beginn.");
            }

            if (!d.AnmeldungFuerAlle && d.AnmeldungGruppen.Count == 0)
            {
                return Fehler.Validierung("planungen.anmeldung_gruppen", "Bitte mindestens eine Einsatzgruppe für die Anmeldung wählen.");
            }
        }

        Titel = titel;
        Meldung = meldung;
        EinsatztypId = d.EinsatztypId;
        Alle = d.Alle;
        ImPlan = d.ImPlan;
        Beginn = d.Beginn;
        Ende = d.Ende;
        Ort = string.IsNullOrEmpty(ort) ? null : ort;
        Angaben = string.IsNullOrEmpty(angaben) ? null : angaben;
        AnmeldungAn = d.AnmeldungAn;
        AnmeldungFuerAlle = d.AnmeldungFuerAlle;
        Anmeldeschluss = d.AnmeldungAn ? d.Anmeldeschluss : null;
        AngemeldeteAufbieten = d.AnmeldungAn && d.AngemeldeteAufbieten;
        Ersetzen(_uebungsleitung, leitung);
        Ersetzen(_gruppen, d.Alle ? [] : d.Gruppen.Distinct());
        Ersetzen(_personen, d.Personen.Distinct().Where(p => !leitung.Contains(p)));
        Ersetzen(_anmeldungGruppen, d.AnmeldungFuerAlle ? [] : d.AnmeldungGruppen.Distinct());
        _partner = partner;
        return Result.Erfolg();
    }

    private static void Ersetzen(List<Guid> liste, IEnumerable<Guid> neu)
    {
        var werte = neu.ToList();
        liste.Clear();
        liste.AddRange(werte);
    }
}

/// <summary>Antwort einer Person auf eine geplante Übung (UE-08).</summary>
public sealed class Anmeldung : Entity<Guid>, IMandantGebunden
{
    public const int BemerkungMax = 200;

    private Anmeldung(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Anmeldung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid PlanungId { get; private set; }

    public Guid KontoId { get; private set; }

    /// <summary>«nehme teil» oder «nehme nicht teil».</summary>
    public bool Teilnahme { get; private set; }

    public string? Bemerkung { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public static Result<Anmeldung> Neu(Guid planungId, Guid kontoId, bool teilnahme, string? bemerkung, DateTimeOffset jetzt)
    {
        var a = new Anmeldung(Guid.CreateVersion7()) { PlanungId = planungId, KontoId = kontoId };
        var r = a.Aendern(teilnahme, bemerkung, jetzt);
        return r.IstErfolg ? a : r.Fehler!;
    }

    public Result Aendern(bool teilnahme, string? bemerkung, DateTimeOffset jetzt)
    {
        var b = bemerkung?.Trim();
        if (b?.Length > BemerkungMax)
        {
            return Fehler.Validierung("planungen.bemerkung", $"Bemerkung: höchstens {BemerkungMax} Zeichen.");
        }

        Teilnahme = teilnahme;
        Bemerkung = string.IsNullOrEmpty(b) ? null : b;
        Zeit = jetzt;
        return Result.Erfolg();
    }
}
