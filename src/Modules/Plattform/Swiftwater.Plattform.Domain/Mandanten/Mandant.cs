using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Domain.Mandanten;

public enum MandantStatus
{
    Aktiv = 1,
    Gesperrt = 2,
}

/// <summary>
/// Eine Organisation auf der Plattform (heute: eine Installation). Der Katalog liegt immer in der
/// gemeinsamen Datenbank; die Daten des Mandanten dort oder in einer eigenen Datenbank (ADR 0004).
/// </summary>
[Mandantenuebergreifend("Katalog der Mandanten: Grundlage, um den Mandanten einer Anfrage überhaupt zu bestimmen")]
public sealed class Mandant : Entity<MandantId>
{
    public const int NameMaxLaenge = 100;
    public const int VerbindungsnameMaxLaenge = 100;
    public const int VersionMaxLaenge = 100;

    private Mandant(MandantId id, MandantKennung kennung, string name, DateTimeOffset erstelltAm)
        : base(id)
    {
        Kennung = kennung;
        Name = name;
        Status = MandantStatus.Aktiv;
        ErstelltAm = erstelltAm;
    }

    // Für EF Core
    private Mandant()
        : base(default)
    {
        Kennung = null!;
        Name = null!;
    }

    public MandantKennung Kennung { get; private set; }

    public string Name { get; private set; }

    public MandantStatus Status { get; private set; }

    /// <summary>
    /// Name der Verbindung (<c>ConnectionStrings</c>) einer eigenen Datenbank; leer = gemeinsame Datenbank.
    /// Bewusst nur der Name: Die Verbindung mit Zugangsdaten bleibt in der Konfiguration bzw. im Key Vault.
    /// </summary>
    public string? EigeneVerbindung { get; private set; }

    public DateTimeOffset ErstelltAm { get; private set; }

    /// <summary>Version der Anwendung, die zuletzt für diesen Mandanten lief (VS-09); leer vor dem ersten Lauf.</summary>
    public string? LetzteVersion { get; private set; }

    public bool IstAktiv => Status == MandantStatus.Aktiv;

    /// <summary>Verbindung, über die die Daten des Mandanten gelesen werden.</summary>
    public string Verbindungsname => EigeneVerbindung ?? Verbindungen.System;

    public static Result<Mandant> Anlegen(string? kennung, string? name, DateTimeOffset jetzt)
    {
        var gelesen = MandantKennung.Lesen(kennung);
        if (!gelesen.IstErfolg)
        {
            return gelesen.Fehler;
        }

        var geprueft = PruefeName(name);
        return geprueft.IstErfolg
            ? new Mandant(MandantId.Neu(), gelesen.Wert, geprueft.Wert, jetzt)
            : geprueft.Fehler;
    }

    public Result Umbenennen(string? name)
    {
        var geprueft = PruefeName(name);
        if (!geprueft.IstErfolg)
        {
            return geprueft.Fehler;
        }

        Name = geprueft.Wert;
        return Result.Erfolg();
    }

    /// <summary>
    /// Merkt sich die laufende Version (VS-09). Liefert die bisherige, wenn sie sich geändert hat, sonst null;
    /// beim allerersten Lauf ebenfalls null, damit kein Wechsel aus dem Nichts im Log steht.
    /// </summary>
    public string? VersionMerken(string version)
    {
        var bisher = LetzteVersion;
        if (string.Equals(bisher, version, StringComparison.Ordinal))
        {
            return null;
        }

        LetzteVersion = version.Length > VersionMaxLaenge ? version[..VersionMaxLaenge] : version;
        return bisher;
    }

    public void Sperren() => Status = MandantStatus.Gesperrt;

    public void Entsperren() => Status = MandantStatus.Aktiv;

    /// <summary>Verlegt die Daten in eine eigene Datenbank (null = zurück in die gemeinsame).</summary>
    public Result EigeneDatenbankZuweisen(string? verbindungsname)
    {
        var wert = string.IsNullOrWhiteSpace(verbindungsname) ? null : verbindungsname.Trim();
        if (wert is { Length: > VerbindungsnameMaxLaenge })
        {
            return Fehler.Validierung("mandant.verbindung_ungueltig", "Der Name der Verbindung ist zu lang.");
        }

        EigeneVerbindung = wert == Verbindungen.System ? null : wert;
        return Result.Erfolg();
    }

    private static Result<string> PruefeName(string? name)
    {
        var wert = name?.Trim() ?? string.Empty;
        return wert.Length is 0 or > NameMaxLaenge
            ? Fehler.Validierung("mandant.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.")
            : wert;
    }
}
