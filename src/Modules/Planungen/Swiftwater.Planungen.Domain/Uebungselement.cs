using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Domain;

/// <summary>Art eines Übungselements (UE-02).</summary>
public enum Elementart
{
    /// <summary>PLS des Einsatzes setzen oder verschieben.</summary>
    Pls,

    /// <summary>Neuer Rettling mit eigenem PLS.</summary>
    Rettling,

    /// <summary>Sichtung: neuer PLS für den Rettling eines anderen Elements oder neuer (unbekannter) Rettling.</summary>
    Sichtung,

    /// <summary>Neue externe Einsatzkraft.</summary>
    Extern,

    /// <summary>Externe Einsatzkraft eines anderen Elements entfernen.</summary>
    ExternWeg,
}

/// <summary>Angaben eines Übungselements aus dem Formular.</summary>
public sealed record ElementDaten(
    Elementart Art,
    double? Breite,
    double? Laenge,
    int? Vorlauf,
    int? Automatisch,
    string? Meldung,
    Guid? BezugId,
    string? Name,
    string? Beschreibung,
    string? Kuerzel,
    string? Farbe,
    Guid? SpezialrolleId,
    Guid? VorlageId);

/// <summary>
/// Vorbereitetes Ereignis einer Übung (UE-02, UE-03): erst nach der Freigabe (von Hand oder automatisch Minuten nach
/// dem Start) im Einsatz sichtbar. Freigegebene Elemente sind gesperrt.
/// </summary>
public sealed partial class Uebungselement : Entity<Guid>, IMandantGebunden
{
    public const int MeldungMax = 500;
    public const int NameMax = 100;
    public const int BeschreibungMax = 500;
    public const int KuerzelMax = 6;
    public const int MinutenMax = 1440;
    public const int ProPlanungMax = 100;

    private Uebungselement(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Uebungselement()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid PlanungId { get; private set; }

    public int Reihenfolge { get; private set; }

    public Elementart Art { get; private set; }

    /// <summary>Standort; bei <see cref="Elementart.ExternWeg"/> leer (Standort der Einsatzkraft).</summary>
    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    /// <summary>PLS-Zeitpunkt in Minuten vor der Freigabe; leer = die Übungsleitung gibt ihn bei der Freigabe an.</summary>
    public int? Vorlauf { get; private set; }

    /// <summary>Automatische Freigabe Minuten nach dem Start; leer = von Hand.</summary>
    public int? Automatisch { get; private set; }

    /// <summary>Meldung, die bei der Freigabe als Nachricht an alle geht.</summary>
    public string? Meldung { get; private set; }

    /// <summary>Bezug auf ein anderes Element (Sichtung → Rettling, Entfernen → Externe).</summary>
    public Guid? BezugId { get; private set; }

    public string? Name { get; private set; }

    public string? Beschreibung { get; private set; }

    public string? Kuerzel { get; private set; }

    public string? Farbe { get; private set; }

    public Guid? SpezialrolleId { get; private set; }

    public Guid? VorlageId { get; private set; }

    public DateTimeOffset? Freigegeben { get; private set; }

    /// <summary>Angelegter Rettling bzw. angelegte externe Einsatzkraft im Einsatz.</summary>
    public Guid? ErgebnisId { get; private set; }

    public int? ErgebnisNummer { get; private set; }

    public bool IstFreigegeben => Freigegeben is not null;

    public static Result<Uebungselement> Neu(Guid planungId, int reihenfolge, ElementDaten daten)
    {
        var e = new Uebungselement(Guid.CreateVersion7()) { PlanungId = planungId, Reihenfolge = reihenfolge };
        var r = e.Uebernehmen(daten);
        return r.IstErfolg ? e : r.Fehler!;
    }

    /// <summary>Ändern; die Art bleibt, solange andere Elemente darauf verweisen.</summary>
    public Result Aendern(ElementDaten daten, bool referenziert)
    {
        ArgumentNullException.ThrowIfNull(daten);
        if (IstFreigegeben)
        {
            return FreigegebenFehler();
        }

        if (referenziert && daten.Art != Art)
        {
            return Fehler.Konflikt("planungen.element_referenziert", "Andere Elemente beziehen sich auf dieses Element.");
        }

        return Uebernehmen(daten);
    }

    /// <summary>Kopie ohne Freigabe; Bezüge über <paramref name="neueIds"/> umgeschrieben.</summary>
    public Uebungselement Kopieren(Guid planungId, IReadOnlyDictionary<Guid, Guid> neueIds) =>
        new(neueIds[Id])
        {
            PlanungId = planungId,
            Reihenfolge = Reihenfolge,
            Art = Art,
            Breite = Breite,
            Laenge = Laenge,
            Vorlauf = Vorlauf,
            Automatisch = Automatisch,
            Meldung = Meldung,
            BezugId = BezugId is { } b && neueIds.TryGetValue(b, out var n) ? n : null,
            Name = Name,
            Beschreibung = Beschreibung,
            Kuerzel = Kuerzel,
            Farbe = Farbe,
            SpezialrolleId = SpezialrolleId,
            VorlageId = VorlageId,
        };

    /// <summary>Freigabe festhalten (vor der Ausführung; schlägt diese fehl, <see cref="Zuruecksetzen"/>).</summary>
    public Result Freigeben(DateTimeOffset jetzt)
    {
        if (IstFreigegeben)
        {
            return FreigegebenFehler();
        }

        Freigegeben = jetzt;
        return Result.Erfolg();
    }

    public void ErgebnisSetzen(Guid? id, int? nummer)
    {
        ErgebnisId = id;
        ErgebnisNummer = nummer;
    }

    public void Zuruecksetzen()
    {
        Freigegeben = null;
        ErgebnisId = null;
        ErgebnisNummer = null;
    }

    /// <summary>Automatisch fällig: nicht freigegeben, mit Minuten ab Start, und die sind um.</summary>
    public bool Faellig(DateTimeOffset start, DateTimeOffset jetzt) =>
        !IstFreigegeben && Automatisch is { } m && start.AddMinutes(m) <= jetzt;

    public static Fehler FreigegebenFehler() => Fehler.Konflikt("planungen.element_freigegeben", "Freigegebene Elemente sind gesperrt.");

    private static bool Text(string? wert, int max, out string? ergebnis)
    {
        var t = wert?.Trim();
        ergebnis = string.IsNullOrEmpty(t) ? null : t;
        return t is null || t.Length <= max;
    }

    private Result Uebernehmen(ElementDaten d)
    {
        if (!Enum.IsDefined(d.Art))
        {
            return Fehler.Validierung("planungen.element_art", "Unbekannte Art.");
        }

        var ohneOrt = d.Art == Elementart.ExternWeg;
        if (ohneOrt ? d.Breite is not null || d.Laenge is not null : d.Breite is not { } b || d.Laenge is not { } l || b is < -90 or > 90 || l is < -180 or > 180)
        {
            return Fehler.Validierung("planungen.element_ort", "Bitte den Standort auf der Karte wählen.");
        }

        if (d.Vorlauf is < 0 or > MinutenMax || d.Automatisch is < 0 or > MinutenMax)
        {
            return Fehler.Validierung("planungen.element_minuten", $"Minuten: 0 bis {MinutenMax}.");
        }

        if (!Text(d.Meldung, MeldungMax, out var meldung) || !Text(d.Name, NameMax, out var name)
            || !Text(d.Beschreibung, BeschreibungMax, out var beschreibung) || !Text(d.Kuerzel, KuerzelMax, out var kuerzel))
        {
            return Fehler.Validierung("planungen.element_text", $"Meldung höchstens {MeldungMax}, Name {NameMax}, Beschreibung {BeschreibungMax}, Kürzel {KuerzelMax} Zeichen.");
        }

        var farbe = string.IsNullOrWhiteSpace(d.Farbe) ? null : FarbMuster().IsMatch(d.Farbe.Trim()) ? d.Farbe.Trim().ToLowerInvariant() : null;
        if (!string.IsNullOrWhiteSpace(d.Farbe) && farbe is null)
        {
            return Fehler.Validierung("planungen.element_farbe", "Die Farbe muss die Form #rrggbb haben.");
        }

        if (d.Art == Elementart.Extern && name is null && d.VorlageId is null)
        {
            return Fehler.Validierung("planungen.element_name", "Die externe Einsatzkraft braucht einen Namen oder eine Vorlage.");
        }

        if ((d.Art == Elementart.ExternWeg) != (d.BezugId is not null) && d.Art != Elementart.Sichtung)
        {
            return Fehler.Validierung("planungen.element_bezug", "Dieser Bezug passt nicht zur Art.");
        }

        var mitPerson = d.Art is Elementart.Rettling or Elementart.Sichtung or Elementart.Extern;
        var mitExtern = d.Art == Elementart.Extern;
        Art = d.Art;
        Breite = d.Breite;
        Laenge = d.Laenge;
        Vorlauf = d.Art == Elementart.ExternWeg ? null : d.Vorlauf;
        Automatisch = d.Automatisch;
        Meldung = meldung;
        BezugId = d.BezugId;
        Name = mitPerson && !(d.Art == Elementart.Sichtung && d.BezugId is not null) ? name : null;
        Beschreibung = mitPerson && !(d.Art == Elementart.Sichtung && d.BezugId is not null) ? beschreibung : null;
        Kuerzel = mitExtern ? kuerzel : null;
        Farbe = mitExtern ? farbe : null;
        SpezialrolleId = mitExtern ? d.SpezialrolleId : null;
        VorlageId = mitExtern ? d.VorlageId : null;
        return Result.Erfolg();
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex FarbMuster();
}
