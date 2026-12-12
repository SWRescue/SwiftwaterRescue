using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>
/// Teilnahme einer Person an einem Einsatz (EI-04, EI-07): Einrückoption, Spezialrolle und Standort (EK-01).
/// Je Person und Einsatz gibt es eine Zeile; Austreten und Wiedereinstieg ändern sie, das Einsatzlog hält den Verlauf.
/// </summary>
public sealed partial class Teilnahme : Entity<Guid>, IMandantGebunden
{
    private Teilnahme(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Teilnahme()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    public Guid EinrueckoptionId { get; private set; }

    public Guid? SpezialrolleId { get; private set; }

    public DateTimeOffset Angenommen { get; private set; }

    public DateTimeOffset? Ausgetreten { get; private set; }

    /// <summary>Erste Annahme; bleibt beim Wiedereintritt, für die Reaktionszeit (LO-05).</summary>
    public DateTimeOffset? ErstAngenommen { get; private set; }

    /// <summary>Summe der abgeschlossenen Teilnahmeabschnitte in Sekunden (Einsatzzeit, LO-05).</summary>
    public double Sekunden { get; private set; }

    /// <summary>Von der Einsatzleitung entfernt (EI-11).</summary>
    public bool Entfernt { get; private set; }

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    /// <summary>Genauigkeit in Metern.</summary>
    public double? Genauigkeit { get; private set; }

    public DateTimeOffset? StandortZeit { get; private set; }

    /// <summary>Von Hand gesetzt statt vom Gerät gemessen.</summary>
    public bool StandortManuell { get; private set; }

    public bool Aktiv => Ausgetreten is null;

    public static Teilnahme Annehmen(Guid einsatzId, Guid kontoId, Guid einrueckoptionId, DateTimeOffset jetzt) =>
        new(Guid.CreateVersion7()) { EinsatzId = einsatzId, KontoId = kontoId, EinrueckoptionId = einrueckoptionId, Angenommen = jetzt, ErstAngenommen = jetzt };

    /// <summary>
    /// Einsatzzeit bis <paramref name="jetzt"/>: abgeschlossene Abschnitte plus der laufende. Teilnahmen von vor der
    /// Summierung haben nur den letzten Abschnitt (Angenommen bis Ausgetreten).
    /// </summary>
    public TimeSpan Einsatzzeit(DateTimeOffset jetzt)
    {
        var offen = Aktiv ? jetzt - Angenommen : Sekunden <= 0 && Ausgetreten is { } a ? a - Angenommen : TimeSpan.Zero;
        return TimeSpan.FromSeconds(Sekunden) + (offen > TimeSpan.Zero ? offen : TimeSpan.Zero);
    }

    /// <summary>Wieder eintreten oder die Einrückoption wechseln.</summary>
    public void Wiedereintreten(Guid einrueckoptionId, DateTimeOffset jetzt)
    {
        if (!Aktiv)
        {
            Angenommen = jetzt;
            Ausgetreten = null;
            Entfernt = false;
        }

        EinrueckoptionId = einrueckoptionId;
    }

    public void Austreten(DateTimeOffset jetzt, bool entfernt)
    {
        if (!Aktiv)
        {
            return;
        }

        Ausgetreten = jetzt;
        Sekunden += Math.Max(0, (jetzt - Angenommen).TotalSeconds);
        Entfernt = entfernt;
        SpezialrolleId = null;
        VorOrtAbschliessen(jetzt);
        StatusLoeschen();
    }

    public void RolleSetzen(Guid? spezialrolleId) => SpezialrolleId = spezialrolleId;

    public Result StandortSetzen(double? breite, double? laenge, double? genauigkeit, bool manuell, DateTimeOffset jetzt)
    {
        if (!Pruefen.Koordinaten(breite, laenge) || genauigkeit is < 0 or > 100_000 || (genauigkeit is { } g && !double.IsFinite(g)))
        {
            return Fehler.Validierung("einsatz.standort_ungueltig", "Ungültiger Standort.");
        }

        Breite = breite;
        Laenge = laenge;
        Genauigkeit = breite is null ? null : genauigkeit;
        StandortZeit = breite is null ? null : jetzt;
        StandortManuell = breite is not null && manuell;
        return Result.Erfolg();
    }

    /// <summary>Letzten Standort entfernen (Stufe «Replay pseudonymisieren»).</summary>
    public void StandortEntfernen()
    {
        Breite = null;
        Laenge = null;
        Genauigkeit = null;
        StandortZeit = null;
        (FahrtBreite, FahrtLaenge, FahrtSeit, FahrtZuletzt) = (null, null, null, null);
    }

    /// <summary>Teilnahme vom Konto lösen (Stufe «Teilnahmen vom Konto lösen», LO-07).</summary>
    public void VomKontoLoesen(Guid pseudonym)
    {
        KontoId = pseudonym;
        StandortEntfernen();
        ZielEntfernen();
    }
}
