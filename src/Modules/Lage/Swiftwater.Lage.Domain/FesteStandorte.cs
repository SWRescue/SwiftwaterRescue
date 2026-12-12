using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Domain;

/// <summary>Kategorie fester Standorte (MB-07, MB-09), z. B. Bootseinwasserungen.</summary>
public sealed class Standortkategorie : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 60;

    private Standortkategorie(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Standortkategorie()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Im Fenster «Ansicht» ohne eigene Wahl eingeblendet.</summary>
    public bool Eingeblendet { get; private set; } = true;

    /// <summary>Standorte stehen im Fenster «Markierungen» immer zuoberst (MB-18).</summary>
    public bool Priorisiert { get; private set; }

    public int Sortierung { get; set; }

    public static Result<Standortkategorie> Anlegen(string? name, bool eingeblendet, int sortierung, bool priorisiert = false)
    {
        var k = new Standortkategorie(Guid.CreateVersion7()) { Sortierung = sortierung };
        var r = k.Aendern(name, eingeblendet, priorisiert);
        return r.IstErfolg ? k : r.Fehler!;
    }

    public Result Aendern(string? name, bool eingeblendet, bool priorisiert = false)
    {
        if (Texte.Kurz(name, NameMaxLaenge) is not { } n)
        {
            return Fehler.Validierung("lage.name_fehlt", "Name fehlt.");
        }

        Name = n;
        Eingeblendet = eingeblendet;
        Priorisiert = priorisiert;
        return Result.Erfolg();
    }
}

/// <summary>Wirkung einer Eigenschaft fester Standorte (MB-14).</summary>
public enum Wirkung
{
    /// <summary>Nur Anzeige.</summary>
    Anzeige,

    /// <summary>Warnung in der Flussdistanz, im Suchgebiet hervorgehoben (WZ-04).</summary>
    Warnung,

    /// <summary>Begrenzt das Suchgebiet wie ein Sicherungsposten (Flusssperre, SG-17).</summary>
    Sperre,

    /// <summary>Schwallbetrieb (Kraftwerk): Hinweis bei Pegel und Abfluss.</summary>
    Schwall,
}

/// <summary>Eigenschaft fester Standorte (MB-14), z. B. «Wehr» mit Wirkung «begrenzt Suchgebiet».</summary>
public sealed class Standorteigenschaft : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 60;

    private Standorteigenschaft(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Standorteigenschaft()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Kurzzeichen oder Emoji für die Anzeige.</summary>
    public string? Symbol { get; private set; }

    public string? Farbe { get; private set; }

    public Wirkung Wirkung { get; private set; }

    public bool Aktiv { get; private set; } = true;

    public int Sortierung { get; set; }

    public static Result<Standorteigenschaft> Anlegen(string? name, string? symbol, string? farbe, Wirkung wirkung, bool aktiv, int sortierung)
    {
        var e = new Standorteigenschaft(Guid.CreateVersion7()) { Sortierung = sortierung };
        var r = e.Aendern(name, symbol, farbe, wirkung, aktiv);
        return r.IstErfolg ? e : r.Fehler!;
    }

    public Result Aendern(string? name, string? symbol, string? farbe, Wirkung wirkung, bool aktiv)
    {
        if (Texte.Kurz(name, NameMaxLaenge) is not { } n)
        {
            return Fehler.Validierung("lage.name_fehlt", "Name fehlt.");
        }

        if (!Enum.IsDefined(wirkung))
        {
            return Fehler.Validierung("lage.wirkung_ungueltig", "Unbekannte Wirkung.");
        }

        Name = n;
        Symbol = Texte.Kurz(symbol, 8);
        Farbe = Texte.Farbe(farbe);
        Wirkung = wirkung;
        Aktiv = aktiv;
        return Result.Erfolg();
    }
}

/// <summary>Navigationspunkt eines festen Standorts (MB-15), z. B. Zufahrt.</summary>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Notiz">Kommentar, höchstens 120 Zeichen.</param>
public sealed record Navigationspunkt(double Breite, double Laenge, string? Notiz);

/// <summary>Stand eines Objekts aus den Geodaten beim Übernehmen bzw. letzten Abgleich (MB-16, MB-17).</summary>
/// <param name="Ref">OSM-Kennung, z. B. «W123».</param>
/// <param name="Art">Objektart.</param>
/// <param name="Name">Name in OSM.</param>
/// <param name="Gewaesser">Name des Gewässers.</param>
/// <param name="Merkmale">Ausgewählte OSM-Merkmale.</param>
/// <param name="Breite">Bezugspunkt.</param>
/// <param name="Laenge">Bezugspunkt.</param>
/// <param name="Punkte">Linie oder Fläche, sonst null.</param>
/// <param name="Linie">Punkte bilden eine Linie.</param>
public sealed partial record Quellstand(
    string Ref,
    string Art,
    string Name,
    string? Gewaesser,
    IReadOnlyDictionary<string, string> Merkmale,
    double Breite,
    double Laenge,
    IReadOnlyList<Koordinate>? Punkte,
    bool Linie)
{
    /// <summary>Lageänderung ab so vielen Metern gilt als geändert.</summary>
    public const double Verschiebung = 25;

    public const int MaxZusammengefasst = 20;

    public bool Gueltig => RefMuster().IsMatch(Ref) && new Koordinate(Breite, Laenge).Gueltig && Name.Length <= 200
        && Merkmale.Count <= 50 && (Punkte is null || (Punkte.Count <= 2000 && Punkte.All(p => p.Gueltig)));

    /// <summary>Unterschiede zu einem neueren Stand; null = gleich.</summary>
    public Abweichung? Vergleichen(Quellstand neu)
    {
        var merkmale = Merkmale.Keys.Union(neu.Merkmale.Keys)
            .Where(k => k != "name" && Merkmale.GetValueOrDefault(k) != neu.Merkmale.GetValueOrDefault(k))
            .Order(StringComparer.Ordinal)
            .ToList();
        var form = (Punkte is null) != (neu.Punkte is null) || Linie != neu.Linie
            || (Punkte is not null && (Punkte.Count != neu.Punkte!.Count || Punkte.Zip(neu.Punkte).Any(p => Geometrie.Distanz(p.First, p.Second) > Verschiebung)));
        var m = Geometrie.Distanz(new Koordinate(Breite, Laenge), new Koordinate(neu.Breite, neu.Laenge));
        var a = new Abweichung(Ref, Name != neu.Name ? neu.Name : null, merkmale, form, m > Verschiebung ? (int)Math.Round(m) : null, false);
        return a.Leer ? null : a;
    }

    [GeneratedRegex(@"^[NWRX]\d{1,15}$")]
    private static partial Regex RefMuster();
}

/// <summary>Abweichung eines Objekts von seinem übernommenen Stand.</summary>
/// <param name="Ref">OSM-Kennung.</param>
/// <param name="NeuerName">Neuer Name, falls geändert.</param>
/// <param name="Merkmale">Geänderte Merkmale.</param>
/// <param name="Form">Form oder Punkte geändert.</param>
/// <param name="Verschoben">Verschiebung in Metern.</param>
/// <param name="Entfernt">Nicht mehr in der Quelle.</param>
public sealed record Abweichung(string Ref, string? NeuerName, IReadOnlyList<string> Merkmale, bool Form, int? Verschoben, bool Entfernt)
{
    public bool Leer => NeuerName is null && Merkmale.Count == 0 && !Form && Verschoben is null && !Entfernt;
}

/// <summary>Ergebnis des letzten Abgleichs mit der Quelle (MB-17).</summary>
public enum Quellenstatus
{
    Aktuell,
    Geaendert,
    Entfernt,
}

/// <summary>
/// Fester Standort (MB-03): Punkt, Bereich (MB-08) oder Linie (MB-11) mit Kategorie, Eigenschaften und
/// Navigationspunkten; optional mit Objekten der Geodaten verknüpft (MB-16, MB-17).
/// </summary>
public sealed class FesterStandort : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 80;
    public const int BeschreibungMaxLaenge = 500;
    public const int KuerzelMaxLaenge = 4;
    public const int MaxNavigationspunkte = 10;

    private List<Koordinate> _punkte = [];
    private List<Guid> _eigenschaften = [];
    private List<Navigationspunkt> _navigation = [];
    private List<Quellstand> _quelle = [];
    private List<Quellstand> _quelleNeu = [];
    private List<Abweichung> _abweichungen = [];

    private FesterStandort(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private FesterStandort()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Beschreibung { get; private set; }

    /// <summary>Kürzel im Marker (nur Punkte).</summary>
    public string? Kuerzel { get; private set; }

    public string? Farbe { get; private set; }

    public Form Form { get; private set; }

    public IReadOnlyList<Koordinate> Punkte => _punkte;

    /// <summary>Bezugspunkt (Navigation, Listen, Startansicht).</summary>
    public double Breite { get; private set; }

    public double Laenge { get; private set; }

    public bool Aktiv { get; private set; } = true;

    public Guid? KategorieId { get; private set; }

    /// <summary>Reihenfolge innerhalb der Kategorie (MB-09); null = nach Name.</summary>
    public int? Sortierung { get; set; }

    public IReadOnlyList<Guid> Eigenschaften => _eigenschaften;

    public IReadOnlyList<Navigationspunkt> Navigation => _navigation;

    /// <summary>Objekte der Geodaten (eines oder zusammengefasst mehrere); leer = von Hand erfasst.</summary>
    public IReadOnlyList<Quellstand> Quelle => _quelle;

    public DateTimeOffset? QuelleUebernommen { get; private set; }

    public DateTimeOffset? QuelleGeprueft { get; private set; }

    public Quellenstatus? QuelleStatus { get; private set; }

    /// <summary>Neuer Stand der Quelle bei Abweichung.</summary>
    public IReadOnlyList<Quellstand> QuelleNeu => _quelleNeu;

    public IReadOnlyList<Abweichung> Abweichungen => _abweichungen;

    public static Result<FesterStandort> Anlegen(StandortAngaben angaben, IReadOnlyList<Quellstand>? quelle, DateTimeOffset jetzt)
    {
        var s = new FesterStandort(Guid.CreateVersion7());
        if (quelle is { Count: > 0 })
        {
            if (quelle.Count > Quellstand.MaxZusammengefasst || quelle.Any(q => !q.Gueltig) || quelle.Select(q => q.Ref).Distinct().Count() != quelle.Count)
            {
                return Fehler.Validierung("lage.quelle_ungueltig", "Ungültiges Objekt der Geodaten.");
            }

            s._quelle = [.. quelle];
            s.QuelleUebernommen = jetzt;
            s.QuelleGeprueft = jetzt;
            s.QuelleStatus = Quellenstatus.Aktuell;
        }

        var r = s.Aendern(angaben);
        return r.IstErfolg ? s : r.Fehler!;
    }

    public Result Aendern(StandortAngaben a)
    {
        if (Texte.Kurz(a.Name, NameMaxLaenge) is not { } name)
        {
            return Fehler.Validierung("lage.name_fehlt", "Name fehlt.");
        }

        var punkte = Geometrie.Pruefen(a.Form, a.Punkte);
        if (!punkte.IstErfolg)
        {
            return punkte.Fehler!;
        }

        var beschreibung = a.Beschreibung?.Trim();
        if (beschreibung?.Length > BeschreibungMaxLaenge)
        {
            return Fehler.Validierung("lage.beschreibung_zu_lang", $"Beschreibung höchstens {BeschreibungMaxLaenge} Zeichen.");
        }

        if (a.Navigation is { Count: > MaxNavigationspunkte })
        {
            return Fehler.Validierung("lage.navigation_zu_viele", $"Höchstens {MaxNavigationspunkte} Navigationspunkte je Standort.");
        }

        if (a.Navigation?.Any(n => !new Koordinate(n.Breite, n.Laenge).Gueltig) == true)
        {
            return Fehler.Validierung("lage.koordinaten_ungueltig", "Ungültiger Navigationspunkt.");
        }

        if (KategorieId != a.KategorieId)
        {
            Sortierung = null;
        }

        Name = name;
        Beschreibung = string.IsNullOrEmpty(beschreibung) ? null : beschreibung;
        Form = a.Form;
        _punkte = [.. punkte.Wert];
        var mitte = Geometrie.Mitte(a.Form, _punkte);
        Breite = mitte.Breite;
        Laenge = mitte.Laenge;
        Kuerzel = a.Form == Form.Punkt ? Texte.Kurz(a.Kuerzel, KuerzelMaxLaenge) : null;
        Farbe = Texte.Farbe(a.Farbe);
        Aktiv = a.Aktiv;
        KategorieId = a.KategorieId;
        _eigenschaften = [.. (a.Eigenschaften ?? []).Distinct()];
        if (a.Navigation is not null)
        {
            _navigation = [.. a.Navigation.Select(n => new Navigationspunkt(Geometrie.Runden(n.Breite), Geometrie.Runden(n.Laenge), Texte.Kurz(n.Notiz, 120)))];
        }

        return Result.Erfolg();
    }

    /// <summary>Abgleich (MB-17): neuer Stand je Objekt in der Reihenfolge der Quelle, null = nicht mehr vorhanden.</summary>
    public void Abgleichen(IReadOnlyList<Quellstand?> neu, DateTimeOffset jetzt)
    {
        if (_quelle.Count == 0 || neu.Count != _quelle.Count)
        {
            return;
        }

        var abweichungen = new List<Abweichung>();
        for (var i = 0; i < _quelle.Count; i++)
        {
            if (neu[i] is not { } n)
            {
                abweichungen.Add(new Abweichung(_quelle[i].Ref, null, [], false, null, true));
            }
            else if (_quelle[i].Vergleichen(n) is { } a)
            {
                abweichungen.Add(a);
            }
        }

        QuelleGeprueft = jetzt;
        _abweichungen = abweichungen;
        if (neu.All(n => n is null))
        {
            QuelleStatus = Quellenstatus.Entfernt;
            _quelleNeu = [];
        }
        else if (abweichungen.Count > 0)
        {
            QuelleStatus = Quellenstatus.Geaendert;
            _quelleNeu = [.. neu.Select((n, i) => n ?? _quelle[i])];
        }
        else
        {
            QuelleStatus = Quellenstatus.Aktuell;
            _quelleNeu = [];
        }
    }

    /// <summary>Abweichung zur Kenntnis nehmen: Der neue Stand gilt als übernommen, der Standort bleibt, wie er ist.</summary>
    public void AbweichungBestaetigen()
    {
        if (_quelleNeu.Count == _quelle.Count && _quelleNeu.Count > 0)
        {
            _quelle = [.. _quelleNeu];
        }

        _quelleNeu = [];
        _abweichungen = [];
        QuelleStatus = QuelleStatus == Quellenstatus.Entfernt ? Quellenstatus.Entfernt : Quellenstatus.Aktuell;
    }

    /// <summary>Verknüpfung mit der Quelle lösen: Der Standort wird zu einem von Hand gepflegten.</summary>
    public void QuelleLoesen()
    {
        _quelle = [];
        _quelleNeu = [];
        _abweichungen = [];
        QuelleUebernommen = null;
        QuelleGeprueft = null;
        QuelleStatus = null;
    }
}

/// <summary>Angaben eines festen Standorts aus der Verwaltung.</summary>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Kuerzel">Kürzel (nur Punkte).</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Form">Punkt, Bereich oder Linie.</param>
/// <param name="Punkte">Punkte der Form.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="KategorieId">Kategorie.</param>
/// <param name="Eigenschaften">Eigenschaften.</param>
/// <param name="Navigation">Navigationspunkte; null = unverändert.</param>
public sealed record StandortAngaben(
    string? Name,
    string? Beschreibung,
    string? Kuerzel,
    string? Farbe,
    Form Form,
    IReadOnlyList<Koordinate>? Punkte,
    bool Aktiv,
    Guid? KategorieId,
    IReadOnlyList<Guid>? Eigenschaften,
    IReadOnlyList<Navigationspunkt>? Navigation);
