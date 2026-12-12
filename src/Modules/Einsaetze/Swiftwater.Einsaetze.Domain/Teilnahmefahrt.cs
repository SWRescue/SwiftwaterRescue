namespace Swiftwater.Einsaetze.Domain;

/// <summary>Ein erkannter Fahrtabschnitt (EK-05): Start, aktueller Punkt, Dauer bis zur letzten schnellen Meldung.</summary>
public sealed record Fahrtabschnitt(double VonBreite, double VonLaenge, double NachBreite, double NachLaenge, double Meter, double Sekunden, bool Beendet);

/// <summary>
/// Fahrterkennung (EK-05) und «Suchgebiet erreicht» (EK-06) einer Teilnahme. Eine Fahrt beginnt mit der ersten
/// Standortmeldung, die schneller als <see cref="FahrtTempo"/> ist, und endet nach <see cref="FahrtStopp"/> ohne schnelle
/// Meldung; lange Fahrten werden alle <see cref="FahrtAbschnitt"/> als «unterwegs» gemeldet.
/// </summary>
public sealed partial class Teilnahme
{
    /// <summary>Ab ca. 25 km/h zwischen zwei Meldungen gilt eine Bewegung als Fahrt.</summary>
    public const double FahrtTempo = 7;

    /// <summary>Kürzere Fahrten und GPS-Sprünge werden nicht gemeldet.</summary>
    public const double FahrtMindestMeter = 500;

    public static readonly TimeSpan FahrtStopp = TimeSpan.FromSeconds(90);

    public static readonly TimeSpan FahrtAbschnitt = TimeSpan.FromMinutes(10);

    public double? FahrtBreite { get; private set; }

    public double? FahrtLaenge { get; private set; }

    /// <summary>Beginn des laufenden Fahrtabschnitts.</summary>
    public DateTimeOffset? FahrtSeit { get; private set; }

    /// <summary>Letzte schnelle Meldung; leer = keine Fahrt.</summary>
    public DateTimeOffset? FahrtZuletzt { get; private set; }

    /// <summary>Beendete Fahrten dieser Teilnahme (Statistik, LO-05).</summary>
    public int Fahrten { get; private set; }

    /// <summary>Summe der gemeldeten Fahrtabschnitte in Metern (Luftlinie).</summary>
    public double FahrtMeter { get; private set; }

    /// <summary>Zeitpunkt, zu dem die Person das Suchgebiet erstmals erreicht hat.</summary>
    public DateTimeOffset? SuchgebietErreicht { get; private set; }

    /// <summary>
    /// Verfolgt die Fahrt mit einer neuen Standortmeldung. <paramref name="zaehlt"/> ist falsch bei Meldungen von Hand
    /// oder am Gewässer (Boot). Gibt einen zu meldenden Abschnitt zurück (beendet oder lang unterwegs), sonst null.
    /// </summary>
    public Fahrtabschnitt? FahrtVerfolgen(double? alteBreite, double? alteLaenge, DateTimeOffset? alteZeit, double breite, double laenge, DateTimeOffset jetzt, bool zaehlt)
    {
        var schnell = false;
        if (zaehlt && alteBreite is { } ab && alteLaenge is { } al && alteZeit is { } az)
        {
            var sekunden = (jetzt - az).TotalSeconds;
            schnell = sekunden >= 4 && Distanz(ab, al, breite, laenge) / sekunden >= FahrtTempo;
        }

        if (FahrtZuletzt is not { } zuletzt || FahrtBreite is not { } vb || FahrtLaenge is not { } vl || FahrtSeit is not { } seit)
        {
            if (schnell)
            {
                (FahrtBreite, FahrtLaenge, FahrtSeit, FahrtZuletzt) = (alteBreite, alteLaenge, alteZeit, jetzt);
            }

            return null;
        }

        var ende = !schnell && jetzt - zuletzt >= FahrtStopp;
        var lang = schnell && jetzt - seit >= FahrtAbschnitt;
        if (!ende && !lang)
        {
            if (schnell)
            {
                FahrtZuletzt = jetzt;
            }

            return null;
        }

        var meter = Distanz(vb, vl, breite, laenge);
        var dauer = Math.Max(1, ((ende ? zuletzt : jetzt) - seit).TotalSeconds);
        if (ende)
        {
            (FahrtBreite, FahrtLaenge, FahrtSeit, FahrtZuletzt) = (null, null, null, null);
        }
        else
        {
            (FahrtBreite, FahrtLaenge, FahrtSeit, FahrtZuletzt) = (breite, laenge, jetzt, jetzt);
        }

        if (meter < FahrtMindestMeter)
        {
            return null;
        }

        FahrtMeter += meter;
        Fahrten += ende ? 1 : 0;
        return new Fahrtabschnitt(vb, vl, breite, laenge, meter, dauer, ende);
    }

    /// <summary>Hält fest, dass die Person das Suchgebiet erreicht hat; wahr nur beim ersten Mal.</summary>
    public bool SuchgebietErreichen(DateTimeOffset jetzt)
    {
        if (SuchgebietErreicht is not null)
        {
            return false;
        }

        SuchgebietErreicht = jetzt;
        return true;
    }

    private static double Distanz(double b1, double l1, double b2, double l2)
    {
        static double Rad(double g) => g * Math.PI / 180;
        var db = Rad(b2 - b1);
        var dl = Rad(l2 - l1);
        var a = (Math.Sin(db / 2) * Math.Sin(db / 2)) + (Math.Cos(Rad(b1)) * Math.Cos(Rad(b2)) * Math.Sin(dl / 2) * Math.Sin(dl / 2));
        return 2 * 6_371_008.8 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}
