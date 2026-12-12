using System.Globalization;
using Swiftwater.Lage.Contracts;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

/// <summary>Abbildung zwischen Domain und Contracts.</summary>
internal static class Abbildung
{
    public static IReadOnlyList<double[]> AlsDto(this IReadOnlyList<Koordinate> punkte) => [.. punkte.Select(p => new[] { p.Breite, p.Laenge })];

    /// <summary>[Breite, Länge] je Punkt; ungültige Einträge ergeben ungültige Koordinaten (NaN).</summary>
    public static IReadOnlyList<Koordinate> AlsKoordinaten(this IReadOnlyList<double[]>? punkte) =>
        [.. (punkte ?? []).Select(p => p is [var b, var l] ? new Koordinate(b, l) : new Koordinate(double.NaN, double.NaN))];

    public static Form AlsForm(this Lageform form) => form switch
    {
        Lageform.Bereich => Form.Bereich,
        Lageform.Linie => Form.Linie,
        _ => Form.Punkt,
    };

    public static Lageform AlsDto(this Form form) => form switch
    {
        Form.Bereich => Lageform.Bereich,
        Form.Linie => Lageform.Linie,
        _ => Lageform.Punkt,
    };

    public static Wirkung AlsWirkung(this StandortWirkung w) => (Wirkung)(int)w;

    /// <summary>Art des Log-Eintrags einer neuen Markierung.</summary>
    public static string Logart(Markierung m) => m.Form switch { Form.Linie => "linie", Form.Bereich => "bereich", _ => "markierung" };

    /// <summary>Angaben des Log-Eintrags einer neuen Markierung (Länge, Fläche bzw. Standort).</summary>
    public static Dictionary<string, string> Logdaten(Markierung m)
    {
        var daten = new Dictionary<string, string> { ["name"] = m.Name, ["punkte"] = m.Punkte.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        switch (m.Form)
        {
            case Form.Linie:
                daten["km"] = Zahl(Geometrie.Laenge(m.Punkte) / 1000, "0.##");
                break;
            case Form.Bereich:
                daten["ha"] = Zahl(Geometrie.FlaecheHektaren(m.Punkte), "0.#");
                break;
            default:
                daten["breite"] = Zahl(m.Punkte[0].Breite);
                daten["laenge"] = Zahl(m.Punkte[0].Laenge);
                break;
        }

        return daten;
    }

    public static MarkierungDto AlsDto(this Markierung m) =>
        new(m.Id, m.Form.AlsDto(), m.Name, m.Farbe, m.Symbol, m.Punkte.AlsDto(), m.ErstelltVon, m.Erstellt, m.KonzeptId, m.AuftragRolleId);

    public static StandortkategorieDto AlsDto(this Standortkategorie k) => new(k.Id, k.Name, k.Eingeblendet, k.Sortierung, k.Priorisiert);

    public static StandorteigenschaftDto AlsDto(this Standorteigenschaft e) =>
        new(e.Id, e.Name, e.Symbol, e.Farbe, (StandortWirkung)(int)e.Wirkung, e.Aktiv, e.Sortierung);

    public static QuellstandDto AlsDto(this Quellstand q) =>
        new(q.Ref, q.Art, q.Name, q.Gewaesser, q.Merkmale, q.Breite, q.Laenge, q.Punkte?.AlsDto(), q.Linie);

    public static Quellstand AlsDomain(this QuellstandDto q) =>
        new(q.Ref, q.Art, q.Name.Trim(), q.Gewaesser, q.Merkmale ?? new Dictionary<string, string>(), q.Breite, q.Laenge, q.Punkte is null ? null : q.Punkte.AlsKoordinaten(), q.Linie);

    public static FesterStandortDto AlsDto(this FesterStandort s, bool mitQuelle) => new(
        s.Id, s.Name, s.Beschreibung, s.Kuerzel, s.Farbe, s.Form.AlsDto(), s.Punkte.AlsDto(), s.Breite, s.Laenge, s.Aktiv, s.KategorieId, s.Sortierung,
        s.Eigenschaften, [.. s.Navigation.Select(n => new NavigationspunktDto(n.Breite, n.Laenge, n.Notiz))],
        !mitQuelle || s.Quelle.Count == 0 ? null : new StandortquelleDto(
            [.. s.Quelle.Select(AlsDto)], s.QuelleUebernommen, s.QuelleGeprueft, s.QuelleStatus is { } st ? (Abgleichstatus)(int)st : null,
            [.. s.QuelleNeu.Select(AlsDto)],
            [.. s.Abweichungen.Select(a => new AbweichungDto(a.Ref, a.NeuerName, a.Merkmale, a.Form, a.Verschoben, a.Entfernt))]));

    public static StandortAngaben AlsAngaben(this FesterStandortAnfrage a) => new(
        a.Name, a.Beschreibung, a.Kuerzel, a.Farbe, a.Form.AlsForm(), a.Punkte.AlsKoordinaten(), a.Aktiv, a.KategorieId, a.Eigenschaften,
        a.Navigation?.Select(n => new Navigationspunkt(n.Breite, n.Laenge, n.Notiz)).ToList());

    public static EinsatzsymbolDto AlsDto(this Einsatzsymbol s) => new(s.Schluessel, s.Satz, s.Kategorie, s.Name, s.AnkerUnten);

    public static KarteDto AlsDto(this Kartenanbieter k, string? eigeneKarte) =>
        new(k.Schluessel, k.Name, k.Art, k.Schluessel == Kataloge.EigeneKarte ? eigeneKarte ?? string.Empty : k.Url, k.Subdomains, k.Quellenangabe, k.QuellenLink, k.MaxZoom, k.NativZoom, k.Abdeckung);

    /// <summary>Zahl für Logdaten (invariant, Punkt als Dezimaltrenner).</summary>
    public static string Zahl(double wert, string format = "0.#####") => wert.ToString(format, CultureInfo.InvariantCulture);

    public static string Zeit(DateTimeOffset zeit) => zeit.ToString("O", CultureInfo.InvariantCulture);

    public static readonly Fehler NichtGefunden = Fehler.NichtGefunden("lage.nicht_gefunden", "Nicht gefunden.");

    public static readonly Fehler KeineLeitung = Fehler.Verboten("einsatz.keine_leitung", "Nur die Einsatzleitung darf das.");

    public static readonly Fehler KeineTeilnahme = Fehler.Verboten("einsatz.keine_teilnahme", "Nur wer teilnimmt, darf das.");

    public static readonly Fehler FunktionAus = Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");
}
