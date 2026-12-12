using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Domain;

/// <summary>Kartenanbieter je Einsatztyp (KA-02): ausgeschaltete und eigener Standard.</summary>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Aus">Beim Typ ausgeschaltete Anbieter.</param>
/// <param name="Standard">Standard des Typs; null = der allgemeine.</param>
public sealed record TypKarten(Guid EinsatztypId, IReadOnlyList<string> Aus, string? Standard);

/// <summary>Vorgaben je Objektart beim Übernehmen aus den Geodaten (MB-16).</summary>
/// <param name="Art">Objektart.</param>
/// <param name="KategorieId">Kategorie der neuen Standorte.</param>
/// <param name="Eigenschaften">Eigenschaften der neuen Standorte.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="ImEinsatz">In der Geodaten-Ebene der Einsatz-App angeboten (KA-16).</param>
/// <param name="NurPunkt">Immer als Punkt übernehmen statt wie in der Quelle.</param>
public sealed record ObjektartVorgabe(string Art, Guid? KategorieId, IReadOnlyList<Guid> Eigenschaften, string? Farbe, string? Kuerzel, bool ImEinsatz, bool NurPunkt);

/// <summary>
/// Einstellungen der Lage je Organisation: Kartenanbieter (KA-13, KA-15), Koordinatensystem (WZ-03), Einsatzsymbole
/// (MB-13), Navigations-Apps (WZ-02), Vergleichsgeschwindigkeiten der Flussdistanz (WZ-01), abgesuchte Strecken (SG-24)
/// und Vorgaben der Geodaten (MB-16). Eine Zeile je Mandant.
/// </summary>
public sealed partial class Lageeinstellungen : Entity<Guid>, IMandantGebunden
{
    public const int SichtweiteMax = 200;
    public const int VerblassenMin = 1;
    public const int VerblassenMax = 48;

    private List<string> _karten = [.. Kataloge.Kartenanbieter.Where(k => k.Standard).Select(k => k.Schluessel)];
    private List<string> _kartenReihenfolge = [.. Kataloge.Kartenanbieter.Select(k => k.Schluessel)];
    private List<TypKarten> _kartenJeTyp = [];
    private List<string> _symbolsaetze = [.. Kataloge.Symbolsaetze.Select(s => s.Schluessel)];
    private List<string> _symboleAus = [];
    private List<string> _navigationAus = [];
    private List<double> _vergleich = [10, 20, 30];
    private List<ObjektartVorgabe> _objektarten = [];

    private Lageeinstellungen(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Lageeinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Eingeschaltete Anbieter.</summary>
    public IReadOnlyList<string> Karten => _karten;

    /// <summary>Reihenfolge aller Anbieter (fehlende hinten angehängt).</summary>
    public IReadOnlyList<string> KartenReihenfolge => [.. _kartenReihenfolge.Intersect(AlleKarten).Union(AlleKarten)];

    public string StandardKarte { get; private set; } = Kataloge.StandardKarte;

    public IReadOnlyList<TypKarten> KartenJeTyp => _kartenJeTyp;

    public string Koordinatensystem { get; private set; } = "lv95";

    /// <summary>Distanz «im Einsatzgebiet» im Fenster «Markierungen» (MB-18), km.</summary>
    public double StandortNaeheKm { get; private set; } = 10;

    public IReadOnlyList<string> Symbolsaetze => _symbolsaetze;

    public IReadOnlyList<string> SymboleAus => _symboleAus;

    /// <summary>Markierungen auch ohne Symbol erlaubt.</summary>
    public bool OhneSymbol { get; private set; } = true;

    /// <summary>Die Vorgabe-Eigenschaft «Schwallbetrieb (Kraftwerk)» wurde angelegt (PA-20); gelöscht wird sie nicht wieder erzeugt.</summary>
    public bool SchwallVorgabe { get; private set; }

    public void SchwallVorgabeAngelegt() => SchwallVorgabe = true;

    public IReadOnlyList<string> NavigationAus => _navigationAus;

    public string NavigationStandard { get; private set; } = "google";

    /// <summary>Vergleichsgeschwindigkeiten der Flussdistanz in km/h.</summary>
    public IReadOnlyList<double> Vergleichsgeschwindigkeiten => _vergleich;

    /// <summary>Sichtweite über das Ufergebiet hinaus (m).</summary>
    public int AbsucheSichtweite { get; private set; } = 30;

    /// <summary>Abgesuchte Abschnitte verblassen über so viele Stunden.</summary>
    public int AbsucheVerblassen { get; private set; } = 2;

    public IReadOnlyList<ObjektartVorgabe> Objektarten => _objektarten;

    private static IEnumerable<string> AlleKarten => Kataloge.Kartenanbieter.Select(k => k.Schluessel);

    public static Lageeinstellungen Neu() => new(Guid.CreateVersion7());

    /// <summary>Eingeschaltete Symbole in Katalogreihenfolge.</summary>
    public IReadOnlyList<Einsatzsymbol> AktiveSymbole =>
        [.. Kataloge.Symbole.Where(s => _symbolsaetze.Contains(s.Satz) && !_symboleAus.Contains(s.Schluessel))];

    /// <summary>Eingeschaltete Navigations-Apps, mindestens eine.</summary>
    public IReadOnlyList<string> NavigationsApps
    {
        get
        {
            var an = Kataloge.NavigationsApps.Except(_navigationAus).ToList();
            return an.Count > 0 ? an : ["google"];
        }
    }

    /// <summary>Anbieter für ein Gerät: eingeschaltete ohne die des Typs, in der Reihenfolge; Standard des Typs oder der allgemeine.</summary>
    public (IReadOnlyList<string> Karten, string Standard) KartenFuer(Guid? einsatztypId, bool eigeneKarte)
    {
        var typ = einsatztypId is null ? null : _kartenJeTyp.FirstOrDefault(t => t.EinsatztypId == einsatztypId);
        var liste = KartenReihenfolge.Where(k => _karten.Contains(k) && typ?.Aus.Contains(k) != true && (eigeneKarte || k != Kataloge.EigeneKarte)).ToList();
        if (liste.Count == 0)
        {
            liste.Add(Kataloge.StandardKarte);
        }

        var standard = typ?.Standard is { } s && liste.Contains(s) ? s : liste.Contains(StandardKarte) ? StandardKarte : liste[0];
        return (liste, standard);
    }

    public Result KarteAendern(KarteAngaben a)
    {
        var alle = AlleKarten.ToHashSet();
        if (a.Karten.Concat(a.Reihenfolge).Any(k => !alle.Contains(k)) || a.KartenJeTyp.SelectMany(t => t.Aus).Any(k => !alle.Contains(k)))
        {
            return Fehler.Validierung("lage.karte_unbekannt", "Unbekannter Kartenanbieter.");
        }

        if (a.Karten.Count == 0)
        {
            return Fehler.Validierung("lage.karte_keine", "Mindestens ein Kartenanbieter muss eingeschaltet bleiben.");
        }

        if (!a.Karten.Contains(a.StandardKarte))
        {
            return Fehler.Validierung("lage.karte_standard", "Der Standard muss ein eingeschalteter Kartenanbieter sein.");
        }

        if (!Kataloge.Koordinatensysteme.Contains(a.Koordinatensystem))
        {
            return Fehler.Validierung("lage.koordinatensystem_unbekannt", "Unbekanntes Koordinatensystem.");
        }

        if (!double.IsFinite(a.StandortNaeheKm) || a.StandortNaeheKm is < 0 or > 200)
        {
            return Fehler.Validierung("lage.naehe_ungueltig", "Distanz: 0 bis 200 km.");
        }

        var saetze = Kataloge.Symbolsaetze.Select(s => s.Schluessel).ToHashSet();
        var symbole = Kataloge.Symbole.Select(s => s.Schluessel).ToHashSet();
        if (a.Symbolsaetze.Any(s => !saetze.Contains(s)) || a.SymboleAus.Any(s => !symbole.Contains(s)))
        {
            return Fehler.Validierung("lage.symbol_unbekannt", "Unbekanntes Symbol.");
        }

        _karten = [.. a.Karten.Distinct()];
        _kartenReihenfolge = [.. a.Reihenfolge.Distinct()];
        StandardKarte = a.StandardKarte;
        _kartenJeTyp = [.. a.KartenJeTyp
            .GroupBy(t => t.EinsatztypId)
            .Select(g => g.Last())
            .Select(t => new TypKarten(t.EinsatztypId, [.. t.Aus.Distinct()], t.Standard is { } s && alle.Contains(s) ? s : null))
            .Where(t => t.Aus.Count > 0 || t.Standard is not null)];
        Koordinatensystem = a.Koordinatensystem;
        StandortNaeheKm = Math.Round(a.StandortNaeheKm, 2);
        _symbolsaetze = [.. a.Symbolsaetze.Distinct()];
        _symboleAus = [.. a.SymboleAus.Distinct()];
        OhneSymbol = a.OhneSymbol;
        return Result.Erfolg();
    }

    public Result FunktionenAendern(IReadOnlyList<string> navigationAus, string navigationStandard, IReadOnlyList<double> vergleich, int sichtweite, int verblassen)
    {
        if (navigationAus.Any(n => !Kataloge.NavigationsApps.Contains(n)) || !Kataloge.NavigationsApps.Contains(navigationStandard))
        {
            return Fehler.Validierung("lage.navigation_unbekannt", "Unbekannte Navigations-App.");
        }

        if (navigationAus.Contains(navigationStandard))
        {
            return Fehler.Validierung("lage.navigation_standard", "Der Standard muss eine eingeschaltete App sein.");
        }

        if (vergleich.Count > 5 || vergleich.Any(v => !double.IsFinite(v) || v <= 0 || v > 200))
        {
            return Fehler.Validierung("lage.vergleich_ungueltig", "Höchstens 5 Vergleichsgeschwindigkeiten zwischen 0 und 200 km/h.");
        }

        if (sichtweite is < 0 or > SichtweiteMax || verblassen is < VerblassenMin or > VerblassenMax)
        {
            return Fehler.Validierung("lage.absuche_ungueltig", "Sichtweite 0 bis 200 m, Verblassen 1 bis 48 Stunden.");
        }

        _navigationAus = [.. navigationAus.Distinct()];
        NavigationStandard = navigationStandard;
        _vergleich = [.. vergleich.Select(v => Math.Round(v, 1)).Distinct().Order()];
        AbsucheSichtweite = sichtweite;
        AbsucheVerblassen = verblassen;
        return Result.Erfolg();
    }

    /// <summary>Vorgaben je Objektart (MB-16); <paramref name="arten"/> = bekannte Objektarten.</summary>
    public Result ObjektartenAendern(IReadOnlyList<ObjektartVorgabe> vorgaben, IReadOnlyCollection<string> arten)
    {
        if (vorgaben.Any(v => !arten.Contains(v.Art)))
        {
            return Fehler.Validierung("lage.objektart_unbekannt", "Unbekannte Objektart.");
        }

        _objektarten = [.. vorgaben
            .GroupBy(v => v.Art)
            .Select(g => g.Last())
            .Select(v => v with { Eigenschaften = [.. v.Eigenschaften.Distinct()], Farbe = Texte.Farbe(v.Farbe), Kuerzel = Texte.Kurz(v.Kuerzel, FesterStandort.KuerzelMaxLaenge) })];
        return Result.Erfolg();
    }

    public static bool SchluesselGueltig(string wert) => SchluesselMuster().IsMatch(wert);

    [GeneratedRegex("^[a-z0-9_-]{1,40}$")]
    private static partial Regex SchluesselMuster();
}

/// <summary>Einstellungen «Karte» der Verwaltung (Recht «Karte einstellen»).</summary>
/// <param name="Karten">Eingeschaltete Anbieter.</param>
/// <param name="Reihenfolge">Reihenfolge der Anbieter.</param>
/// <param name="StandardKarte">Standard.</param>
/// <param name="KartenJeTyp">Abweichungen je Einsatztyp.</param>
/// <param name="Koordinatensystem">Vorgabe der Organisation.</param>
/// <param name="StandortNaeheKm">Distanz «im Einsatzgebiet».</param>
/// <param name="Symbolsaetze">Eingeschaltete Symbolsätze.</param>
/// <param name="SymboleAus">Einzeln ausgeschaltete Symbole.</param>
/// <param name="OhneSymbol">Markierungen ohne Symbol erlaubt.</param>
public sealed record KarteAngaben(
    IReadOnlyList<string> Karten,
    IReadOnlyList<string> Reihenfolge,
    string StandardKarte,
    IReadOnlyList<TypKarten> KartenJeTyp,
    string Koordinatensystem,
    double StandortNaeheKm,
    IReadOnlyList<string> Symbolsaetze,
    IReadOnlyList<string> SymboleAus,
    bool OhneSymbol);
