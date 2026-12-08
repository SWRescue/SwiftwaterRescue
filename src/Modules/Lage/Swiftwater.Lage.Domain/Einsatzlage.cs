using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Domain;

/// <summary>PLS eines Rettlings mit Zeitpunkt (SG-02, SG-03).</summary>
/// <param name="RettlingId">Rettling.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Zeit">Beginn der Drift.</param>
public sealed record RettlingPls(Guid RettlingId, double Breite, double Laenge, DateTimeOffset Zeit);

/// <summary>
/// Lage eines Einsatzes: PLS (SG-01, SG-03), PLS der Rettlinge (SG-02), Fliessgeschwindigkeit (SG-04) und Flusssperren
/// (SG-18). Eine Zeile je Einsatz, Kennung = Einsatz.
/// </summary>
public sealed class Einsatzlage : Entity<Guid>, IMandantGebunden
{
    public const double MaxFliessgeschwindigkeit = 15;
    public const int QuelleMaxLaenge = 120;

    private List<Guid> _sperrenAus = [];
    private List<RettlingPls> _rettlinge = [];

    private Einsatzlage(Guid einsatzId)
        : base(einsatzId)
    {
    }

    // Für EF Core
    private Einsatzlage()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public double? PlsBreite { get; private set; }

    public double? PlsLaenge { get; private set; }

    /// <summary>Zeitpunkt des PLS; null = Alarmeingang.</summary>
    public DateTimeOffset? PlsZeit { get; private set; }

    /// <summary>Fliessgeschwindigkeit in m/s.</summary>
    public double? Fliessgeschwindigkeit { get; private set; }

    /// <summary>Übernommen aus einer Vorhersage (Messstation), sonst von Hand.</summary>
    public string? FliessQuelle { get; private set; }

    /// <summary>Flusssperren fester Standorte berücksichtigen (SG-17, SG-18).</summary>
    public bool SperrenAn { get; private set; } = true;

    /// <summary>Einzeln ausgenommene feste Standorte.</summary>
    public IReadOnlyList<Guid> SperrenAus => _sperrenAus;

    public IReadOnlyList<RettlingPls> Rettlinge => _rettlinge;

    public static Einsatzlage Neu(Guid einsatzId) => new(einsatzId);

    /// <summary>Setzt den PLS; <paramref name="zeit"/> null oder gleich der Alarmzeit = Alarmeingang.</summary>
    public Result PlsSetzen(double breite, double laenge, DateTimeOffset? zeit, DateTimeOffset alarmzeit, DateTimeOffset jetzt)
    {
        var geprueft = PlsPruefen(breite, laenge, zeit, jetzt);
        if (!geprueft.IstErfolg)
        {
            return geprueft;
        }

        PlsBreite = Geometrie.Runden(breite);
        PlsLaenge = Geometrie.Runden(laenge);
        PlsZeit = zeit is null || zeit == alarmzeit ? null : zeit;
        return Result.Erfolg();
    }

    public void PlsEntfernen()
    {
        PlsBreite = null;
        PlsLaenge = null;
        PlsZeit = null;
    }

    public Result RettlingPlsSetzen(Guid rettlingId, double breite, double laenge, DateTimeOffset? zeit, DateTimeOffset alarmzeit, DateTimeOffset jetzt)
    {
        var geprueft = PlsPruefen(breite, laenge, zeit, jetzt);
        if (!geprueft.IstErfolg)
        {
            return geprueft;
        }

        _rettlinge = [.. _rettlinge.Where(r => r.RettlingId != rettlingId), new RettlingPls(rettlingId, Geometrie.Runden(breite), Geometrie.Runden(laenge), zeit ?? alarmzeit)];
        return Result.Erfolg();
    }

    public bool RettlingPlsEntfernen(Guid rettlingId)
    {
        var vorher = _rettlinge.Count;
        _rettlinge = [.. _rettlinge.Where(r => r.RettlingId != rettlingId)];
        return _rettlinge.Count != vorher;
    }

    public Result FliessgeschwindigkeitSetzen(double meterProSekunde, string? quelle)
    {
        var v = Math.Round(meterProSekunde, 2, MidpointRounding.AwayFromZero);
        if (!double.IsFinite(v) || v <= 0 || v > MaxFliessgeschwindigkeit)
        {
            return Fehler.Validierung("lage.fliess_ungueltig", "Die Fliessgeschwindigkeit muss zwischen 0 und 15 m/s liegen.");
        }

        Fliessgeschwindigkeit = v;
        FliessQuelle = Texte.Kurz(quelle, QuelleMaxLaenge);
        return Result.Erfolg();
    }

    /// <summary>Alle Flusssperren berücksichtigen oder nicht; liefert, ob sich etwas geändert hat.</summary>
    public bool SperrenSchalten(bool an)
    {
        var geaendert = SperrenAn != an;
        SperrenAn = an;
        return geaendert;
    }

    /// <summary>Einen Standort ausnehmen oder wieder berücksichtigen; liefert, ob sich etwas geändert hat.</summary>
    public bool SperreAusnehmen(Guid standortId, bool aus)
    {
        if (aus == _sperrenAus.Contains(standortId))
        {
            return false;
        }

        _sperrenAus = aus ? [.. _sperrenAus, standortId] : [.. _sperrenAus.Where(s => s != standortId)];
        return true;
    }

    private static Result PlsPruefen(double breite, double laenge, DateTimeOffset? zeit, DateTimeOffset jetzt)
    {
        if (!new Koordinate(breite, laenge).Gueltig)
        {
            return Fehler.Validierung("lage.koordinaten_ungueltig", "Ungültige Koordinaten.");
        }

        if (zeit is { } z && (z > jetzt.AddMinutes(5) || z < jetzt.AddDays(-7)))
        {
            return Fehler.Validierung("lage.pls_zeit_ungueltig", "Der Zeitpunkt des PLS liegt höchstens 7 Tage zurück und nicht in der Zukunft.");
        }

        return Result.Erfolg();
    }
}
