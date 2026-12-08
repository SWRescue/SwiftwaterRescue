using Swiftwater.SharedKernel;

namespace Swiftwater.Sicherheit.Domain;

/// <summary>Ein Aufenthalt im Wasser (WZT-01 bis WZT-10).</summary>
public sealed class Wasserzeit : Entity<Guid>, IMandantGebunden
{
    private Wasserzeit(Guid id, Guid einsatzId, Guid kontoId, DateTimeOffset start, string kaelteschutz, bool automatisch, Guid? gestartetVon)
        : base(id)
    {
        EinsatzId = einsatzId;
        KontoId = kontoId;
        Start = start;
        Kaelteschutz = kaelteschutz;
        Automatisch = automatisch;
        GestartetVon = gestartetVon;
    }

    // Für EF Core
    private Wasserzeit()
        : this(Guid.Empty, Guid.Empty, Guid.Empty, default, Wasserzeitvorgaben.Nass, false, null)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    public DateTimeOffset Start { get; private set; }

    public DateTimeOffset? Ende { get; private set; }

    public string Kaelteschutz { get; private set; }

    /// <summary>Über den Standort erkannt (WZT-07).</summary>
    public bool Automatisch { get; private set; }

    /// <summary>Gestartet durch (Person selbst oder Einsatzleitung); leer = automatisch.</summary>
    public Guid? GestartetVon { get; private set; }

    public Guid? BeendetVon { get; private set; }

    /// <summary>Wassertemperatur, mit der der Richtwert berechnet ist.</summary>
    public double? Grad { get; private set; }

    public int RichtwertS { get; private set; }

    /// <summary>Bereits gemeldete Stufe (1 = Vorwarnung, 2 = Richtwert erreicht).</summary>
    public int GemeldeteStufe { get; private set; }

    public DateTimeOffset? Gemeldet { get; private set; }

    public bool Laeuft => Ende is null;

    public static Wasserzeit Starten(Guid einsatzId, Guid kontoId, string kaelteschutz, bool automatisch, Guid? gestartetVon, DateTimeOffset jetzt, Wasserzeitvorgaben vorgaben, double? grad)
    {
        var w = new Wasserzeit(Guid.CreateVersion7(), einsatzId, kontoId, jetzt, kaelteschutz, automatisch, gestartetVon);
        w.Berechnen(vorgaben, grad, jetzt);
        return w;
    }

    /// <summary>Richtwert neu berechnen (Temperatur oder Kälteschutz geändert); gemeldete Stufen bleiben nur, solange sie noch gelten.</summary>
    public void Berechnen(Wasserzeitvorgaben vorgaben, double? grad, DateTimeOffset jetzt)
    {
        Grad = grad;
        RichtwertS = vorgaben.RichtwertS(Kaelteschutz, grad);
        GemeldeteStufe = Math.Min(GemeldeteStufe, vorgaben.Warnstufe(jetzt - Start, RichtwertS));
    }

    public void KaelteschutzSetzen(string kaelteschutz, Wasserzeitvorgaben vorgaben, DateTimeOffset jetzt)
    {
        Kaelteschutz = kaelteschutz;
        Berechnen(vorgaben, Grad, jetzt);
    }

    /// <summary>Neue Stufe, die noch nicht gemeldet ist, sonst null.</summary>
    public int? NeueStufe(Wasserzeitvorgaben vorgaben, DateTimeOffset jetzt)
    {
        var stufe = vorgaben.Warnstufe(jetzt - Start, RichtwertS);
        if (!Laeuft || stufe <= GemeldeteStufe)
        {
            return null;
        }

        GemeldeteStufe = stufe;
        Gemeldet = jetzt;
        return stufe;
    }

    public bool Beenden(Guid? kontoId, DateTimeOffset jetzt)
    {
        if (!Laeuft)
        {
            return false;
        }

        Ende = jetzt;
        BeendetVon = kontoId;
        return true;
    }

    public TimeSpan Dauer(DateTimeOffset jetzt) => (Ende ?? jetzt) - Start;
}
