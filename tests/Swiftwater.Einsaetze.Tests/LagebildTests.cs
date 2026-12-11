using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Einsaetze.Tests;

/// <summary>Lagebild (LO-21): LV95, Prüfung der Anfrage und Skizze.</summary>
public sealed class LagebildTests
{
    private static string T(string s, IReadOnlyDictionary<string, string>? w) => s;

    [Fact]
    public void Lv95_stimmt_mit_dem_Beispiel_von_swisstopo()
    {
        // Beispiel der Näherungsformeln: 46° 2' 38.87" / 8° 43' 49.79" = 2 699 999.76 / 1 099 999.97
        var (ost, nord) = LagebildPdfHandler.Lv95(46 + (2 / 60.0) + (38.87 / 3600), 8 + (43 / 60.0) + (49.79 / 3600));
        Assert.InRange(ost, 2_699_998, 2_700_002);
        Assert.InRange(nord, 1_099_998, 1_100_002);
    }

    [Fact]
    public void Ausschnitt_und_Suchgebiet_werden_geprueft()
    {
        Assert.True(LagebildPdfHandler.Gueltig(new LagebildPdfAnfrage(false, null, null, null)));
        Assert.True(LagebildPdfHandler.Gueltig(new LagebildPdfAnfrage(false, null, [46, 7, 47, 8], [[[46.5, 7.5]]])));
        Assert.False(LagebildPdfHandler.Gueltig(new LagebildPdfAnfrage(false, null, [47, 8, 46, 7], null)));
        Assert.False(LagebildPdfHandler.Gueltig(new LagebildPdfAnfrage(false, null, [46, 7, 47], null)));
        Assert.False(LagebildPdfHandler.Gueltig(new LagebildPdfAnfrage(false, null, null, [[[95, 7]]])));
    }

    [Fact]
    public void Skizze_umfasst_alle_Punkte_mit_Rand_und_rundem_Massstab()
    {
        var sk = LagebildPdfHandler.Skizzieren(
            null,
            [
                (Skizzenart.Punkt, [[46.95, 7.44]], "#d32f2f", "PLS", 8),
                (Skizzenart.Linie, [[46.95, 7.44], [46.93, 7.40]], "#1e88e5", null, 2.5),
            ],
            T);

        Assert.NotNull(sk);
        Assert.Equal(2, sk.Elemente.Count);
        Assert.All(sk.Elemente.SelectMany(e => e.Punkte), p =>
        {
            Assert.InRange(p[0], 0.05, 0.95);
            Assert.InRange(p[1], 0.05, 0.95);
        });
        Assert.Equal("500 m", sk.Massstab);
        Assert.InRange(sk.MassstabAnteil, 0.1, 0.25);
        Assert.Equal(5, sk.Legende.Count);
    }

    [Fact]
    public void Ausschnitt_laesst_Punkte_ausserhalb_weg_und_ohne_Inhalt_gibt_es_keine_Skizze()
    {
        var sk = LagebildPdfHandler.Skizzieren(
            [46.9, 7.4, 47.0, 7.5],
            [(Skizzenart.Punkt, [[46.95, 7.45]], "rot", "A", 5), (Skizzenart.Punkt, [[46.5, 7.45]], "#00ff00", "B", 5)],
            T);
        var e = Assert.Single(sk!.Elemente);
        Assert.Equal("#6c757d", e.Farbe);
        Assert.Null(LagebildPdfHandler.Skizzieren(null, [], T));
    }
}
