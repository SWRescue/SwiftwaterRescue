using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Tests;

/// <summary>Gemeinsame Einsätze (PO-05, PO-09).</summary>
public sealed class VerbundTests
{
    [Fact]
    public void Gastgeber_haelt_Partner_mit_Gruppen_und_Fehlern_fest()
    {
        var v = Verbund.AlsGastgeber(Guid.NewGuid());
        var p = Guid.NewGuid();
        Assert.True(v.Gastgeber);
        Assert.NotEqual(Guid.Empty, v.Schluessel);

        v.PartnerSetzen(p, "Partner", null, "foederation.nicht_erreichbar", []);
        Assert.False(v.HatPartner(p));
        v.PartnerSetzen(p, "Partner", "e1", null, ["g1"]);
        v.PartnerSetzen(p, "Partner", null, null, ["g2", "g1"]);
        var eintrag = Assert.Single(v.Partner);
        Assert.Equal("e1", eintrag.EinsatzId);
        Assert.Equal(["g1", "g2"], eintrag.Gruppen);
        Assert.True(v.HatPartner(p));

        v.PartnerBeendet(p);
        Assert.True(Assert.Single(v.Partner).Beendet);
        v.PartnerSetzen(p, "Partner", null, null, []);
        Assert.True(Assert.Single(v.Partner).Beendet);
    }

    [Fact]
    public void Mitglied_kennt_Gastgeber_und_Beteiligte()
    {
        var g = Guid.NewGuid();
        var v = Verbund.AlsMitglied(Guid.NewGuid(), Guid.NewGuid(), g, "  Gastgeber  ");
        Assert.False(v.Gastgeber);
        Assert.Equal(g, v.GastgeberPartnerId);
        Assert.Equal("Gastgeber", v.GastgeberName);

        v.BeteiligteSetzen(["A", " ", "B", "A", new string('x', 300)]);
        Assert.Equal(3, v.Beteiligte.Count);
        Assert.Equal(Verbund.NameMaxLaenge, v.Beteiligte[2].Length);

        var jetzt = DateTimeOffset.UtcNow;
        v.Beenden(jetzt);
        v.Beenden(jetzt.AddHours(1));
        Assert.Equal(jetzt, v.Beendet);
    }

    [Fact]
    public void Nachricht_verlangt_Text_und_laesst_sich_anonymisieren()
    {
        var jetzt = DateTimeOffset.UtcNow;
        Assert.Equal("nachricht.text_ungueltig", Verbundnachricht.Neu(Guid.NewGuid(), Guid.NewGuid(), "Org", "Name", null, " ", jetzt).Fehler!.Code);
        Assert.False(Verbundnachricht.Neu(Guid.NewGuid(), Guid.NewGuid(), "Org", "Name", null, new string('x', Verbundnachricht.TextMaxLaenge + 1), jetzt).IstErfolg);

        var konto = Guid.NewGuid();
        var n = Verbundnachricht.Neu(Guid.NewGuid(), Guid.NewGuid(), "Org", "Rita", konto, " Hallo ", jetzt).Wert;
        Assert.Equal("Hallo", n.Text);
        var pseudonym = Guid.NewGuid();
        n.Anonymisieren(pseudonym, "Person 1", "[entfernt]");
        Assert.Equal(pseudonym, n.KontoId);
        Assert.Equal("Person 1", n.Name);
        Assert.Equal("[entfernt]", n.Text);
    }
}
