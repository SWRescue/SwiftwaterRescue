using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Domain;

/// <summary>
/// Wie eine Person in den Einsatz einrückt (EI-05), z. B. «Anfahrt direkt» oder «Koordinator KP Rück»: ob sie
/// den Standort teilt, Leitungsrechte erhält und in der Zahl der Einsatzkräfte zählt. Je Kategorie bleibt
/// mindestens eine aktiv.
/// </summary>
public sealed class Einrueckoption : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 60;
    public const int CodeMaxLaenge = 30;

    private Einrueckoption(string code)
        : base(Guid.CreateVersion7())
    {
        Code = code;
        Name = string.Empty;
    }

    // Für EF Core
    private Einrueckoption()
        : base(Guid.Empty)
    {
        Code = null!;
        Name = null!;
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Stabiler Schlüssel (aus der PHP-Version, z. B. «direct»); neue Optionen erhalten einen erzeugten.</summary>
    public string Code { get; private set; }

    public string Name { get; private set; }

    public Kategorie Kategorie { get; private set; }

    public bool StandortTeilen { get; private set; }

    public bool Leitungsrechte { get; private set; }

    /// <summary>Zählt in der Zahl der Einsatzkräfte.</summary>
    public bool Zaehlt { get; private set; }

    public bool Aktiv { get; private set; }

    /// <summary>Endgültig gelöscht (BE-13): bleibt für bisherige Einsätze stehen, erscheint nirgends mehr.</summary>
    public bool Geloescht { get; private set; }

    public int Reihenfolge { get; private set; }

    public static Result<Einrueckoption> Anlegen(string? code, string? name, Kategorie kategorie, bool standortTeilen, bool leitungsrechte, bool zaehlt, int reihenfolge)
    {
        var option = new Einrueckoption(string.IsNullOrWhiteSpace(code) ? "m_" + Guid.CreateVersion7().ToString("N")[..12] : code.Trim()[..Math.Min(code.Trim().Length, CodeMaxLaenge)])
        {
            Reihenfolge = reihenfolge,
        };
        var ergebnis = option.Aendern(name, kategorie, standortTeilen, leitungsrechte, zaehlt, aktiv: true);
        return ergebnis.IstErfolg ? option : ergebnis.Fehler;
    }

    public Result Aendern(string? name, Kategorie kategorie, bool standortTeilen, bool leitungsrechte, bool zaehlt, bool aktiv)
    {
        if (Text.Pflicht(name, NameMaxLaenge) is not { } wert)
        {
            return Fehler.Validierung("einrueckoption.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        if (!Enum.IsDefined(kategorie))
        {
            return Fehler.Validierung("einrueckoption.kategorie_ungueltig", "Unbekannte Kategorie.");
        }

        Name = wert;
        Kategorie = kategorie;
        StandortTeilen = standortTeilen;
        Leitungsrechte = leitungsrechte;
        Zaehlt = zaehlt;
        Aktiv = aktiv;
        return Result.Erfolg();
    }

    /// <summary>Endgültig löschen (BE-13); nur deaktivierte, damit sie nirgends mehr zur Wahl stehen.</summary>
    public void Loeschen()
    {
        Geloescht = true;
        Aktiv = false;
    }
}
