using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Konzepte.Domain;

/// <summary>Art des Geltungsbereichs (KZ-02).</summary>
public enum Geltung
{
    /// <summary>Bereich auf der Karte (Polygon).</summary>
    Bereich,

    /// <summary>Abschnitt entlang des Gewässers von A bis B mit Puffer.</summary>
    Gewaesser,
}

/// <summary>Verhalten, wenn ein PLS im Geltungsbereich liegt (KZ-04).</summary>
public enum Konzeptverhalten
{
    Aus,
    Hand,
    Vorschlagen,
    Automatisch,
}

/// <summary>Art eines Elements (KZ-03).</summary>
public enum Konzeptelementart
{
    /// <summary>Markierung mit Spezialrolle als Auftrag, optional Zuteilung an Personen und Gruppen.</summary>
    Posten,
    Markierung,
    Bereich,
    Linie,

    /// <summary>Externe Einsatzkraft, optional aus einer Vorlage.</summary>
    Extern,

    /// <summary>Nachricht an alle.</summary>
    Nachricht,

    /// <summary>Einsatzgruppen nachbieten.</summary>
    Nachbieten,
}

/// <summary>Element eines Einsatzkonzepts; welche Angaben gelten, hängt von der Art ab.</summary>
public sealed record Konzeptelement(
    Guid Id,
    Konzeptelementart Art,
    bool Vorausgewaehlt,
    string? Name,
    string? Farbe,
    string? Symbol,
    IReadOnlyList<double[]> Punkte,
    string? Text,
    Guid? SpezialrolleId,
    bool RolleSetzen,
    IReadOnlyList<Guid> Personen,
    IReadOnlyList<Guid> Gruppen,
    string? Fahrzeug,
    string? Kuerzel,
    Guid? VorlageId)
{
    /// <summary>Löst eine Person aus (Nachricht, Nachbieten, Zuteilung eines Postens, KZ-07).</summary>
    public bool BrauchtPerson => Art is Konzeptelementart.Nachricht or Konzeptelementart.Nachbieten
        || (Art == Konzeptelementart.Posten && (Personen.Count > 0 || Gruppen.Count > 0));

    /// <summary>Wird zur Markierung im Einsatz.</summary>
    public bool IstMarkierung => Art is Konzeptelementart.Posten or Konzeptelementart.Markierung or Konzeptelementart.Bereich or Konzeptelementart.Linie;
}

/// <summary>Angaben eines Konzepts aus dem Formular.</summary>
public sealed record KonzeptDaten(
    string Name,
    string? Beschreibung,
    Geltung Geltung,
    IReadOnlyList<double[]> Bereich,
    IReadOnlyList<IReadOnlyList<double[]>> Linien,
    double[]? A,
    double[]? B,
    int Puffer,
    double? Km,
    Konzeptverhalten? Verhalten,
    IReadOnlyList<Guid> Einsatztypen,
    IReadOnlyList<Konzeptelement> Elemente);

/// <summary>
/// Einsatzkonzept (KZ-01 bis KZ-03): vorbereitete Lage für einen Gewässerabschnitt mit Geltungsbereich, Einsatztypen
/// und Elementen. Die Elemente gehören zum Konzept und werden mit ihm gespeichert.
/// </summary>
public sealed partial class Konzept : Entity<Guid>, IMandantGebunden
{
    public const int NameMax = 100;
    public const int BeschreibungMax = 2000;
    public const int TextMax = 500;
    public const int ElementnameMax = 80;
    public const int FahrzeugMax = 60;
    public const int KuerzelMax = 6;
    public const int ElementeMax = 100;
    public const int EckpunkteMax = 200;
    public const int LinienpunkteMax = 5000;
    public const int PufferMin = 10;
    public const int PufferMax = 2000;
    public const int ZuteilungMax = 50;

    private List<double[]> _bereich = [];
    private List<IReadOnlyList<double[]>> _linien = [];
    private List<Guid> _einsatztypen = [];
    private List<Konzeptelement> _elemente = [];

    private Konzept(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Konzept()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Beschreibung { get; private set; }

    public Geltung Geltung { get; private set; }

    /// <summary>Polygon [Breite, Länge] bei <see cref="Geltung.Bereich"/>.</summary>
    public IReadOnlyList<double[]> Bereich => _bereich;

    /// <summary>Weg entlang des Gewässers (von der Verwaltung über das Gewässernetz berechnet).</summary>
    public IReadOnlyList<IReadOnlyList<double[]>> Linien => _linien;

    public double[]? A { get; private set; }

    public double[]? B { get; private set; }

    /// <summary>Puffer um den Abschnitt in Metern.</summary>
    public int Puffer { get; private set; }

    public double? Km { get; private set; }

    /// <summary>Leer = wie beim Einsatztyp eingestellt.</summary>
    public Konzeptverhalten? Verhalten { get; private set; }

    /// <summary>Leer = alle Einsatztypen.</summary>
    public IReadOnlyList<Guid> Einsatztypen => _einsatztypen;

    public IReadOnlyList<Konzeptelement> Elemente => _elemente;

    public int Sortierung { get; private set; }

    public bool Aktiv { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public static Result<Konzept> Neu(KonzeptDaten daten, int sortierung, bool aktiv, DateTimeOffset jetzt)
    {
        var k = new Konzept(Guid.CreateVersion7()) { Sortierung = sortierung, Aktiv = aktiv, Erstellt = jetzt };
        var r = k.Aendern(daten);
        return r.IstErfolg ? k : r.Fehler!;
    }

    public Result Aendern(KonzeptDaten daten)
    {
        ArgumentNullException.ThrowIfNull(daten);
        var name = daten.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > NameMax)
        {
            return Fehler.Validierung("konzepte.name", "Bezeichnung: 1 bis 100 Zeichen.");
        }

        var beschreibung = string.IsNullOrWhiteSpace(daten.Beschreibung) ? null : daten.Beschreibung.Trim();
        if (beschreibung?.Length > BeschreibungMax)
        {
            return Fehler.Validierung("konzepte.beschreibung", "Beschreibung: höchstens 2000 Zeichen.");
        }

        var geltung = GeltungPruefen(daten);
        if (!geltung.IstErfolg)
        {
            return geltung;
        }

        if (daten.Elemente.Count > ElementeMax)
        {
            return Fehler.Validierung("konzepte.zu_viele_elemente", "Höchstens 100 Elemente je Konzept.");
        }

        var elemente = new List<Konzeptelement>();
        foreach (var e in daten.Elemente)
        {
            var geprueft = ElementPruefen(e);
            if (!geprueft.IstErfolg)
            {
                return geprueft.Fehler!;
            }

            elemente.Add(geprueft.Wert);
        }

        if (elemente.Select(e => e.Id).Distinct().Count() != elemente.Count)
        {
            return Fehler.Validierung("konzepte.element", "Ein Element kommt doppelt vor.");
        }

        Name = name;
        Beschreibung = beschreibung;
        Geltung = daten.Geltung;
        if (daten.Geltung == Geltung.Bereich)
        {
            _bereich = [.. daten.Bereich.Select(Runden)];
            _linien = [];
            A = B = null;
            Km = null;
            Puffer = 0;
        }
        else
        {
            _bereich = [];
            _linien = [.. daten.Linien.Select(l => (IReadOnlyList<double[]>)[.. l.Select(Runden)])];
            A = Runden(daten.A!);
            B = Runden(daten.B!);
            Puffer = daten.Puffer;
            Km = daten.Km is { } km ? Math.Round(km, 2) : null;
        }

        Verhalten = daten.Verhalten;
        _einsatztypen = [.. daten.Einsatztypen.Distinct()];
        _elemente = elemente;
        return Result.Erfolg();
    }

    /// <summary>Kopie mit neuen Element-Ids, deaktiviert (KZ-01).</summary>
    public Konzept Kopieren(string name, int sortierung, DateTimeOffset jetzt) => new(Guid.CreateVersion7())
    {
        Name = name.Length > NameMax ? name[..NameMax] : name,
        Beschreibung = Beschreibung,
        Geltung = Geltung,
        _bereich = [.. _bereich],
        _linien = [.. _linien],
        A = A,
        B = B,
        Puffer = Puffer,
        Km = Km,
        Verhalten = Verhalten,
        _einsatztypen = [.. _einsatztypen],
        _elemente = [.. _elemente.Select(e => e with { Id = Guid.CreateVersion7() })],
        Sortierung = sortierung,
        Aktiv = false,
        Erstellt = jetzt,
    };

    public void AktivSetzen(bool aktiv) => Aktiv = aktiv;

    public void SortierungSetzen(int sortierung) => Sortierung = sortierung;

    /// <summary>Person aus den Zuteilungen der Posten nehmen.</summary>
    public void PersonEntfernen(Guid kontoId) =>
        _elemente = [.. _elemente.Select(e => e.Personen.Contains(kontoId) ? e with { Personen = [.. e.Personen.Where(p => p != kontoId)] } : e)];

    /// <summary>Gilt das Konzept für den Einsatztyp?</summary>
    public bool FuerTyp(Guid einsatztypId) => _einsatztypen.Count == 0 || _einsatztypen.Contains(einsatztypId);

    /// <summary>Liegt der Punkt im Geltungsbereich (KZ-04)?</summary>
    public bool Trifft(double breite, double laenge) => Geltung == Geltung.Bereich
        ? _bereich.Count >= 3 && Geometrie.ImPolygon(_bereich, breite, laenge)
        : _linien.Any(l => Geometrie.AbstandZurLinie(l, breite, laenge) <= Puffer);

    private static double[] Runden(double[] p) => [Math.Round(p[0], 6), Math.Round(p[1], 6)];

    private static Result GeltungPruefen(KonzeptDaten d)
    {
        if (d.Geltung == Geltung.Bereich)
        {
            return d.Bereich is { Count: >= 3 and <= EckpunkteMax } && d.Bereich.All(Geometrie.Gueltig)
                ? Result.Erfolg()
                : Fehler.Validierung("konzepte.bereich", "Der Bereich braucht 3 bis 200 gültige Eckpunkte.");
        }

        if (!Geometrie.Gueltig(d.A) || !Geometrie.Gueltig(d.B))
        {
            return Fehler.Validierung("konzepte.ab", "Bitte Anfang und Ende des Abschnitts angeben.");
        }

        if (d.Linien is not { Count: > 0 and <= 50 } || d.Linien.Any(l => l is not { Count: >= 2 } || !l.All(Geometrie.Gueltig))
            || d.Linien.Sum(l => l.Count) > LinienpunkteMax)
        {
            return Fehler.Validierung("konzepte.abschnitt", "Der Abschnitt entlang des Gewässers fehlt; bitte neu berechnen.");
        }

        return d.Puffer is >= PufferMin and <= PufferMax && d.Km is null or >= 0
            ? Result.Erfolg()
            : Fehler.Validierung("konzepte.puffer", "Puffer: 10 bis 2000 Meter.");
    }

    private static Result<Konzeptelement> ElementPruefen(Konzeptelement e)
    {
        static string? Kurz(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        var name = Kurz(e.Name);
        var text = Kurz(e.Text);
        var fahrzeug = Kurz(e.Fahrzeug);
        var kuerzel = Kurz(e.Kuerzel);
        var farbe = Kurz(e.Farbe);
        var symbol = Kurz(e.Symbol);
        var punkte = e.Punkte ?? [];
        var personen = (e.Personen ?? []).Distinct().ToList();
        var gruppen = (e.Gruppen ?? []).Distinct().ToList();
        if (name?.Length > ElementnameMax || text?.Length > TextMax || fahrzeug?.Length > FahrzeugMax || kuerzel?.Length > KuerzelMax || symbol?.Length > 40)
        {
            return Fehler.Validierung("konzepte.element_text", "Name höchstens 80, Text höchstens 500, Fahrzeug höchstens 60, Kürzel höchstens 6 Zeichen.");
        }

        if (farbe is not null && !FarbeRegex().IsMatch(farbe))
        {
            return Fehler.Validierung("konzepte.element_farbe", "Farbe im Format #rrggbb.");
        }

        if (!punkte.All(Geometrie.Gueltig))
        {
            return Fehler.Validierung("konzepte.element_ort", "Ungültige Koordinaten.");
        }

        var (min, max) = e.Art switch
        {
            Konzeptelementart.Posten or Konzeptelementart.Markierung => (1, 1),
            Konzeptelementart.Bereich => (3, EckpunkteMax),
            Konzeptelementart.Linie => (2, EckpunkteMax),
            Konzeptelementart.Extern => (0, 1),
            _ => (0, 0),
        };
        if (punkte.Count < min || punkte.Count > max)
        {
            return Fehler.Validierung("konzepte.element_ort", "Ort fehlt oder passt nicht zur Art des Elements.");
        }

        var ok = e.Art switch
        {
            Konzeptelementart.Posten or Konzeptelementart.Markierung => name is not null || symbol is not null,
            Konzeptelementart.Bereich or Konzeptelementart.Linie => name is not null,
            Konzeptelementart.Extern => name is not null || e.VorlageId is not null,
            Konzeptelementart.Nachricht => text is not null,
            Konzeptelementart.Nachbieten => gruppen.Count > 0,
            _ => false,
        };
        if (!ok)
        {
            return Fehler.Validierung("konzepte.element_angaben", "Angaben fehlen: Name oder Symbol, Text bzw. Einsatzgruppen.");
        }

        if (personen.Count + gruppen.Count > ZuteilungMax || (e.RolleSetzen && e.SpezialrolleId is null))
        {
            return Fehler.Validierung("konzepte.element_zuteilung", "Höchstens 50 Zuteilungen; «Spezialrolle setzen» braucht eine Spezialrolle.");
        }

        var posten = e.Art == Konzeptelementart.Posten;
        var aussen = e.Art == Konzeptelementart.Extern;
        return new Konzeptelement(
            e.Id == Guid.Empty ? Guid.CreateVersion7() : e.Id,
            e.Art,
            e.Vorausgewaehlt,
            e.Art is Konzeptelementart.Nachricht or Konzeptelementart.Nachbieten ? null : name,
            e.IstMarkierung || aussen ? farbe : null,
            e.Art is Konzeptelementart.Posten or Konzeptelementart.Markierung ? symbol : null,
            [.. punkte.Select(Runden)],
            posten || e.Art == Konzeptelementart.Nachricht || aussen ? text : null,
            posten || aussen ? e.SpezialrolleId : null,
            posten && e.RolleSetzen,
            posten ? personen : [],
            posten || e.Art == Konzeptelementart.Nachbieten ? gruppen : [],
            posten ? fahrzeug : null,
            aussen ? kuerzel : null,
            aussen ? e.VorlageId : null);
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex FarbeRegex();
}
