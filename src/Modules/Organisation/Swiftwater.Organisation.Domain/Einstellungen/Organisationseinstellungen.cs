using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Einstellungen;

/// <summary>Anzeige von Geschwindigkeiten (KO-09); gespeichert wird immer in m/s.</summary>
public enum Geschwindigkeitseinheit
{
    MeterProSekunde = 1,
    KilometerProStunde = 2,
    Beide = 3,
}

/// <summary>Allgemeine Einstellungen einer Organisation (ML-03, KO-09, VW-07); eine Zeile je Mandant.</summary>
public sealed class Organisationseinstellungen : Entity<Guid>, IMandantGebunden
{
    public const int ApplogFristStandard = 30;
    public static readonly IReadOnlyList<string> Sprachen = ["de", "en", "fr", "it"];

    private Organisationseinstellungen()
        : base(Guid.CreateVersion7())
    {
        Vorgabesprache = "de";
        Geschwindigkeit = Geschwindigkeitseinheit.MeterProSekunde;
        ApplogFristTage = ApplogFristStandard;
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Vorgabesprache der Organisation (ML-03), wenn eine Person «Automatisch» gewählt hat.</summary>
    public string Vorgabesprache { get; private set; }

    public Geschwindigkeitseinheit Geschwindigkeit { get; private set; }

    /// <summary>Frist des Applikationslogs in Tagen (VW-07).</summary>
    public int ApplogFristTage { get; private set; }

    public static Organisationseinstellungen Standard() => new();

    public Result Aendern(string? sprache, Geschwindigkeitseinheit geschwindigkeit, int applogFristTage)
    {
        var code = sprache?.Trim().ToLowerInvariant();
        if (code is null || !Sprachen.Contains(code))
        {
            return Fehler.Validierung("sprache.unbekannt", $"Die Sprache «{sprache}» wird nicht unterstützt.");
        }

        if (!Enum.IsDefined(geschwindigkeit))
        {
            return Fehler.Validierung("einstellungen.einheit_ungueltig", "Unbekannte Einheit.");
        }

        if (applogFristTage is < 1 or > 365)
        {
            return Fehler.Validierung("einstellungen.frist_ungueltig", "Die Frist liegt zwischen 1 und 365 Tagen.");
        }

        Vorgabesprache = code;
        Geschwindigkeit = geschwindigkeit;
        ApplogFristTage = applogFristTage;
        return Result.Erfolg();
    }
}
