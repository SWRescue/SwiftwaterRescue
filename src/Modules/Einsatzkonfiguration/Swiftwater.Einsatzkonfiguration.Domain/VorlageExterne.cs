using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Domain;

/// <summary>
/// Vorlage für eine externe Einsatzkraft (EX-02), z. B. «Seepolizei» mit Kürzel, Farbe, Spezialrolle und optional
/// festem Standort; beim Erfassen im Einsatz übernommen.
/// </summary>
public sealed class VorlageExterne : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 80;
    public const int BeschreibungMaxLaenge = 500;
    public const int KuerzelMaxLaenge = 4;

    private VorlageExterne()
        : base(Guid.CreateVersion7())
    {
        Name = string.Empty;
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; }

    public string? Beschreibung { get; private set; }

    public Guid? SpezialrolleId { get; private set; }

    /// <summary>Kürzel im Kartensymbol, höchstens 4 Zeichen.</summary>
    public string? Kuerzel { get; private set; }

    public string? Farbe { get; private set; }

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    public bool Aktiv { get; private set; }

    public static Result<VorlageExterne> Anlegen(string? name, string? beschreibung, Guid? spezialrolleId, string? kuerzel, string? farbe, double? breite, double? laenge, bool aktiv)
    {
        var vorlage = new VorlageExterne();
        var ergebnis = vorlage.Aendern(name, beschreibung, spezialrolleId, kuerzel, farbe, breite, laenge, aktiv);
        return ergebnis.IstErfolg ? vorlage : ergebnis.Fehler;
    }

    public Result Aendern(string? name, string? beschreibung, Guid? spezialrolleId, string? kuerzel, string? farbe, double? breite, double? laenge, bool aktiv)
    {
        if (Text.Pflicht(name, NameMaxLaenge) is not { } wert)
        {
            return Fehler.Validierung("vorlage.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        var text = beschreibung?.Trim();
        if (text?.Length > BeschreibungMaxLaenge)
        {
            return Fehler.Validierung("vorlage.beschreibung_zu_lang", $"Die Beschreibung ist höchstens {BeschreibungMaxLaenge} Zeichen lang.");
        }

        var abk = kuerzel?.Trim();
        if (abk?.Length > KuerzelMaxLaenge)
        {
            return Fehler.Validierung("vorlage.kuerzel_zu_lang", $"Das Kürzel ist höchstens {KuerzelMaxLaenge} Zeichen lang.");
        }

        if (!string.IsNullOrEmpty(farbe) && !Domain.Farbe.IstGueltig(farbe))
        {
            return Fehler.Validierung("vorlage.farbe_ungueltig", "Die Farbe muss als #rrggbb angegeben sein.");
        }

        // Standort nur ganz oder gar nicht; ohne Standort wählt man ihn beim Erfassen.
        if (breite is null != laenge is null || breite is < -90 or > 90 || laenge is < -180 or > 180)
        {
            return Fehler.Validierung("vorlage.standort_ungueltig", "Der Standort braucht Breite und Länge in gültigen Grenzen.");
        }

        Name = wert;
        Beschreibung = string.IsNullOrEmpty(text) ? null : text;
        SpezialrolleId = spezialrolleId;
        Kuerzel = string.IsNullOrEmpty(abk) ? null : abk;
        Farbe = string.IsNullOrEmpty(farbe) ? null : farbe.ToLowerInvariant();
        Breite = breite;
        Laenge = laenge;
        Aktiv = aktiv;
        return Result.Erfolg();
    }

    /// <summary>Spezialrolle gelöscht: Vorlage ohne Rolle.</summary>
    public void RolleEntfernen() => SpezialrolleId = null;
}
