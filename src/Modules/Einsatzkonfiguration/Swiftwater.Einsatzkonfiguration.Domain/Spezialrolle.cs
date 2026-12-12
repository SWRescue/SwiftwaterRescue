using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Domain;

/// <summary>
/// Rolle einer Einsatzkraft im Einsatz (EI-09), z. B. «Einsatzleitung» oder «Rettungsboot», mit Farbe auf der Karte
/// (KO-11). Leitung erhält die Rechte der Einsatzleitung, Posten zeigt die Person als Posten (Ende des Suchgebiets).
/// </summary>
public sealed class Spezialrolle : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 60;

    private Spezialrolle()
        : base(Guid.CreateVersion7())
    {
        Name = string.Empty;
        Farbe = "#888888";
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; }

    public string Farbe { get; private set; }

    public Kategorie Kategorie { get; private set; }

    public bool Leitung { get; private set; }

    public bool Posten { get; private set; }

    /// <summary>Darf im Einsatz Nachrichten senden.</summary>
    public bool NachrichtenSenden { get; private set; }

    /// <summary>Darf im Funk sprechen.</summary>
    public bool FunkSenden { get; private set; }

    public bool Aktiv { get; private set; }

    /// <summary>Endgültig gelöscht (BE-13): bleibt für bisherige Einsätze stehen, erscheint nirgends mehr.</summary>
    public bool Geloescht { get; private set; }

    public int Reihenfolge { get; private set; }

    public static Result<Spezialrolle> Anlegen(string? name, string? farbe, Kategorie kategorie, bool leitung, bool posten, bool nachrichten, bool funk, int reihenfolge)
    {
        var rolle = new Spezialrolle { Reihenfolge = reihenfolge };
        var ergebnis = rolle.Aendern(name, farbe, kategorie, leitung, posten, nachrichten, funk, aktiv: true);
        return ergebnis.IstErfolg ? rolle : ergebnis.Fehler;
    }

    public Result Aendern(string? name, string? farbe, Kategorie kategorie, bool leitung, bool posten, bool nachrichten, bool funk, bool aktiv)
    {
        if (Text.Pflicht(name, NameMaxLaenge) is not { } wert)
        {
            return Fehler.Validierung("spezialrolle.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        if (!Domain.Farbe.IstGueltig(farbe))
        {
            return Fehler.Validierung("spezialrolle.farbe_ungueltig", "Die Farbe muss als #rrggbb angegeben sein.");
        }

        if (!Enum.IsDefined(kategorie))
        {
            return Fehler.Validierung("spezialrolle.kategorie_ungueltig", "Unbekannte Kategorie.");
        }

        Name = wert;
        Farbe = farbe!.ToLowerInvariant();
        Kategorie = kategorie;
        Leitung = leitung;
        Posten = posten;
        NachrichtenSenden = nachrichten;
        FunkSenden = funk;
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
