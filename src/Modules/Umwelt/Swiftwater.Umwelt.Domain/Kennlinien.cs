using Swiftwater.SharedKernel;

namespace Swiftwater.Umwelt.Domain;

/// <summary>Ein Punkt der Kennlinie (Kennwerte für die Anzeige).</summary>
/// <param name="Abfluss">m³/s.</param>
/// <param name="Pegel">Wasserspiegel in m ü. M., leer bei der Schätzung nach Strickler.</param>
/// <param name="Flaeche">Benetzte Fläche in m².</param>
/// <param name="Geschwindigkeit">Mittlere Geschwindigkeit in m/s.</param>
public sealed record Kennpunkt(double Abfluss, double? Pegel, double? Flaeche, double Geschwindigkeit);

/// <summary>Querprofil der Flussvermessung des BAFU.</summary>
/// <param name="Gewiss">GEWISS-Adresse (m ab der Mündung).</param>
/// <param name="Abstand">Abstand zur Station in m.</param>
/// <param name="Datum">Datum der Vermessung (JJJJ-MM-TT).</param>
/// <param name="Abschnitt">Name des Vermessungsabschnitts.</param>
/// <param name="Punkte">[Distanz quer, Höhe m ü. M.] von links nach rechts.</param>
public sealed record Querprofil(int Gewiss, int Abstand, string Datum, string Abschnitt, IReadOnlyList<double[]> Punkte);

/// <summary>Punkt des Längenprofils.</summary>
/// <param name="Gewiss">GEWISS-Adresse.</param>
/// <param name="Sohlenbreite">m, leer wenn unbekannt.</param>
/// <param name="Sohle">Mittlere Sohle in m ü. M.</param>
public sealed record Laengspunkt(int Gewiss, double? Sohlenbreite, double Sohle);

/// <summary>Messreihen und Vermessung einer Station, aus denen die Kennlinie entsteht.</summary>
/// <param name="Gwl">Gewässerlaufnummer der Flussvermessung.</param>
/// <param name="Gewiss">GEWISS-Adresse der Station.</param>
/// <param name="Abfluss">Stundenmittel des Abflusses (m³/s).</param>
/// <param name="Pegel">Stundenmittel des Pegels (m ü. M. oder m über Nullpunkt).</param>
/// <param name="Profile">Querprofile nahe der Station.</param>
/// <param name="Laengsprofil">Längenprofil um die Station.</param>
public sealed record Kennlinienrohdaten(
    string Gwl,
    int Gewiss,
    IReadOnlyDictionary<DateTimeOffset, double> Abfluss,
    IReadOnlyDictionary<DateTimeOffset, double> Pegel,
    IReadOnlyList<Querprofil> Profile,
    IReadOnlyList<Laengspunkt> Laengsprofil);

/// <summary>
/// Kennlinie v = a·Q^m einer Station (PA-09, PA-12): aus den Querprofilen der Flussvermessung und den Messreihen (Quelle «profil»),
/// sonst geschätzt nach Strickler aus Sohlenbreite und Gefälle («strickler»), von Hand übersteuert («manuell») oder keine («keine»).
/// </summary>
/// <param name="Quelle">profil, strickler, manuell oder keine.</param>
/// <param name="A">Faktor a, leer = keine Kennlinie.</param>
/// <param name="M">Exponent m.</param>
/// <param name="Gwl">Gewässerlaufnummer.</param>
/// <param name="Gewiss">GEWISS-Adresse der Station.</param>
/// <param name="AbflussTief">Kleinster Abfluss der Messreihe.</param>
/// <param name="AbflussHoch">Grösster Abfluss der Messreihe.</param>
/// <param name="Anzahl">Stundenwerte der Messreihe.</param>
/// <param name="R2">Bestimmtheitsmass der Anpassung.</param>
/// <param name="Kennwerte">Kennwerte für die Tabelle.</param>
/// <param name="Anpassung">[Q, v] der Messpunkte für das Diagramm (höchstens rund 60).</param>
/// <param name="Profile">Verwendete Querprofile.</param>
/// <param name="Meldung">Code des Hinweises: station_fehlt, keine_vermessung, keine_stundenwerte, strickler, kein_profil, berechnung.</param>
/// <param name="Sohlenbreite">Bei «strickler»: Sohlenbreite in m.</param>
/// <param name="Gefaelle">Bei «strickler»: Gefälle (m/m).</param>
public sealed record Kennliniendaten(
    string Quelle,
    double? A,
    double? M,
    string? Gwl,
    int? Gewiss,
    double? AbflussTief,
    double? AbflussHoch,
    int? Anzahl,
    double? R2,
    IReadOnlyList<Kennpunkt> Kennwerte,
    IReadOnlyList<double[]> Anpassung,
    IReadOnlyList<Querprofil> Profile,
    string? Meldung,
    double? Sohlenbreite = null,
    double? Gefaelle = null)
{
    public const string Profil = "profil";
    public const string Strickler = "strickler";
    public const string Manuell = "manuell";
    public const string Keine = "keine";

    public static Kennliniendaten Ohne(string meldung, string? gwl = null, int? gewiss = null) =>
        new(Keine, null, null, gwl, gewiss, null, null, null, null, [], [], [], meldung);

    public bool Vorhanden => A is > 0 && M is not null;
}

/// <summary>Kennlinie einer Station im Mandanten; eine Zeile je Station.</summary>
public sealed class Kennlinie : Entity<Guid>, IMandantGebunden
{
    /// <summary>Nachts neu berechnen, wenn älter.</summary>
    public static readonly TimeSpan Alter = TimeSpan.FromHours(20);

    private Kennlinie(Guid id, string stationId)
        : base(id) => StationId = stationId;

    // Für EF Core
    private Kennlinie()
        : this(Guid.Empty, string.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string StationId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Gewaesser { get; private set; } = string.Empty;

    public Kennliniendaten Daten { get; private set; } = Kennliniendaten.Ohne("berechnung");

    /// <summary>Von Hand übersteuert: Neuberechnungen ändern a und m nicht.</summary>
    public bool Manuell { get; private set; }

    public DateTimeOffset Aktualisiert { get; private set; }

    public static Kennlinie Neu(string stationId, string name, string gewaesser, Kennliniendaten daten, DateTimeOffset jetzt)
    {
        var k = new Kennlinie(Guid.CreateVersion7(), stationId) { Name = Kuerzen(name), Gewaesser = Kuerzen(gewaesser) };
        k.Nachfuehren(daten, jetzt);
        return k;
    }

    public bool Veraltet(DateTimeOffset jetzt) => jetzt - Aktualisiert >= Alter;

    /// <summary>Neues Ergebnis der Berechnung; bei «manuell» bleiben a und m.</summary>
    public void Nachfuehren(Kennliniendaten daten, DateTimeOffset jetzt)
    {
        Daten = Manuell ? daten with { Quelle = Kennliniendaten.Manuell, A = Daten.A, M = Daten.M } : daten;
        Aktualisiert = jetzt;
    }

    public Result Uebersteuern(double a, double m, DateTimeOffset jetzt)
    {
        if (a is <= 0 or > 10 || double.IsNaN(a) || m is <= 0 or >= 1.2 || double.IsNaN(m))
        {
            return Fehler.Validierung("kennlinie.ungueltig", "a muss zwischen 0 und 10, m zwischen 0 und 1.2 liegen.");
        }

        Manuell = true;
        Daten = Daten with { Quelle = Kennliniendaten.Manuell, A = Math.Round(a, 5), M = Math.Round(m, 4) };
        Aktualisiert = jetzt;
        return Result.Erfolg();
    }

    /// <summary>Übersteuerung aufheben; das neue Ergebnis gilt.</summary>
    public void Zuruecksetzen(Kennliniendaten daten, DateTimeOffset jetzt)
    {
        Manuell = false;
        Nachfuehren(daten, jetzt);
    }

    public double? Geschwindigkeit(double abfluss) => Fliessrechnung.V(Daten.A, Daten.M, abfluss);

    private static string Kuerzen(string s) => s.Length > 80 ? s[..80] : s;
}

/// <summary>Spanne der Driftgeschwindigkeit in m/s.</summary>
/// <param name="Tief">Untergrenze.</param>
/// <param name="Hoch">Obergrenze (mit der Zusatzmarge der Hauptströmung).</param>
/// <param name="Mitte">Mitte (ohne Marge), Vorschlag für die Fliessgeschwindigkeit.</param>
public sealed record Driftspanne(double Tief, double Hoch, double Mitte);

/// <summary>Faktoren der Driftgeschwindigkeit (PA-09).</summary>
/// <param name="Tief">Faktor der Untergrenze.</param>
/// <param name="Hoch">Faktor der Obergrenze.</param>
/// <param name="MargeProzent">Zusatzmarge der Obergrenze in %.</param>
public sealed record Driftfaktoren(double Tief, double Hoch, double MargeProzent);

/// <summary>Rechnungen der Kennlinie und der Driftgeschwindigkeit (PA-09).</summary>
public static class Fliessrechnung
{
    private static readonly double[] Quantile = [0.05, 0.25, 0.5, 0.75, 0.95, 0.999];
    private static readonly double[] QuantileKurz = [0.05, 0.5, 0.95];

    /// <summary>Mittlere Geschwindigkeit ≈ 0.85 × Oberflächengeschwindigkeit.</summary>
    public const double Oberflaeche = 0.85;

    /// <summary>Mindestens so viele Wertepaare für eine Anpassung.</summary>
    public const int MindestPaare = 20;

    public static double? V(double? a, double? m, double q) => a is > 0 && m is { } mm && q > 0 ? a.Value * Math.Pow(q, mm) : null;

    /// <summary>Driftspanne bei einem Abfluss; <paramref name="tief"/>/<paramref name="hoch"/> = Spanne der Vorhersage, sonst der Abfluss.</summary>
    public static Driftspanne? Drift(double? a, double? m, double q, Driftfaktoren f, double? tief = null, double? hoch = null, double faktor = 1.0)
    {
        if (V(a, m, q) is not { } v)
        {
            return null;
        }

        var vt = V(a, m, tief ?? q) ?? v;
        var vh = V(a, m, hoch ?? q) ?? v;
        return new Driftspanne(
            Math.Round(f.Tief * vt * faktor / Oberflaeche, 2),
            Math.Round(f.Hoch * vh * faktor * (1 + (f.MargeProzent / 100)) / Oberflaeche, 2),
            Math.Round((f.Tief + f.Hoch) / 2 * v * faktor / Oberflaeche, 2));
    }

    /// <summary>Benetzte Fläche beim Wasserspiegel (m ü. M.); Lücken über 50 m gelten als ausserhalb des Gerinnes.</summary>
    public static double Flaeche(IReadOnlyList<double[]> punkte, double spiegel)
    {
        var flaeche = 0.0;
        for (var i = 1; i < punkte.Count; i++)
        {
            var (x1, z1) = (punkte[i - 1][0], punkte[i - 1][1]);
            var (x2, z2) = (punkte[i][0], punkte[i][1]);
            var dx = x2 - x1;
            if (dx is > 50 or <= 0)
            {
                continue;
            }

            var d1 = spiegel - z1;
            var d2 = spiegel - z2;
            if (d1 <= 0 && d2 <= 0)
            {
                continue;
            }

            if (d1 > 0 && d2 > 0)
            {
                flaeche += (d1 + d2) / 2 * dx;
            }
            else
            {
                var mx = Math.Max(d1, d2);
                flaeche += mx * (mx / (Math.Abs(d1) + Math.Abs(d2))) * dx / 2;
            }
        }

        return flaeche;
    }

    /// <summary>Anpassung v = a·Q^m im log-log-Raum; leer bei weniger als <see cref="MindestPaare"/> Paaren.</summary>
    public static (double A, double M, double R2)? Anpassen(IReadOnlyList<(double Q, double V)> paare)
    {
        var n = paare.Count;
        if (n < MindestPaare)
        {
            return null;
        }

        double sx = 0, sy = 0, sxx = 0, sxy = 0;
        foreach (var (q, v) in paare)
        {
            var x = Math.Log(q);
            var y = Math.Log(v);
            sx += x;
            sy += y;
            sxx += x * x;
            sxy += x * y;
        }

        var nenner = (n * sxx) - (sx * sx);
        if (Math.Abs(nenner) < 1e-9)
        {
            return null;
        }

        var m = ((n * sxy) - (sx * sy)) / nenner;
        var a = Math.Exp((sy - (m * sx)) / n);
        var my = sy / n;
        double ss = 0, sr = 0;
        foreach (var (q, v) in paare)
        {
            var y = Math.Log(v);
            ss += (y - my) * (y - my);
            var r = y - Math.Log(a) - (m * Math.Log(q));
            sr += r * r;
        }

        return (a, m, ss > 0 ? 1 - (sr / ss) : 1.0);
    }

    /// <summary>Gefälle (m/m) aus dem Längenprofil ±1 km um die Station, leer wenn zu kurz.</summary>
    public static double? Gefaelle(IReadOnlyList<Laengspunkt> lp, int g)
    {
        Laengspunkt? unten = null, oben = null;
        foreach (var x in lp)
        {
            if (x.Gewiss >= g - 1000 && (unten is null || x.Gewiss < unten.Gewiss))
            {
                unten = x;
            }

            if (x.Gewiss <= g + 1000 && (oben is null || x.Gewiss > oben.Gewiss))
            {
                oben = x;
            }
        }

        return unten is not null && oben is not null && oben.Gewiss - unten.Gewiss > 200
            ? Math.Max(0.00005, (oben.Sohle - unten.Sohle) / (oben.Gewiss - unten.Gewiss))
            : null;
    }

    /// <summary>Kennlinie aus Messreihen und Vermessung: Querprofile, sonst Strickler, sonst keine.</summary>
    public static Kennliniendaten Berechnen(Kennlinienrohdaten r)
    {
        if (r.Abfluss.Count == 0)
        {
            return Kennliniendaten.Ohne("keine_stundenwerte", r.Gwl, r.Gewiss);
        }

        var qTief = Math.Round(r.Abfluss.Values.Min(), 1);
        var qHoch = Math.Round(r.Abfluss.Values.Max(), 1);
        var profile = r.Profile.OrderBy(p => p.Abstand).Take(2).ToList();

        // Pegel in m ü. M.: Fläche aus den Querprofilen, jeder dritte Stundenwert
        if (profile.Count > 0 && r.Pegel.Count > 0 && r.Pegel.Values.Min() > 150)
        {
            var paare = new List<(double Q, double V, double W, double A)>();
            var i = 0;
            foreach (var (t, q) in r.Abfluss.OrderBy(x => x.Key))
            {
                if (i++ % 3 != 0 || q <= 0 || !r.Pegel.TryGetValue(t, out var w))
                {
                    continue;
                }

                var flaechen = profile.Select(p => Flaeche(p.Punkte, w)).Where(f => f > 1).ToList();
                if (flaechen.Count == 0)
                {
                    continue;
                }

                var v = q / flaechen.Average();
                if (v is > 0.05 and < 6)
                {
                    paare.Add((q, v, w, flaechen.Average()));
                }
            }

            if (Anpassen([.. paare.Select(p => (p.Q, p.V))]) is { } f && f.M is > 0 and < 1.2)
            {
                var sortiert = paare.OrderBy(p => p.Q).ToList();
                var np = sortiert.Count;
                var kennwerte = Quantile
                    .Select(p => sortiert[Math.Min(np - 1, (int)Math.Floor(p * np))])
                    .Select(x => new Kennpunkt(Math.Round(x.Q), Math.Round(x.W, 2), Math.Round(x.A), Math.Round(x.V, 2)))
                    .ToList();
                var schritt = Math.Max(1, np / 60);
                var anpassung = new List<double[]>();
                for (var j = 0; j < np; j += schritt)
                {
                    anpassung.Add([Math.Round(sortiert[j].Q, 1), Math.Round(sortiert[j].V, 3)]);
                }

                return new Kennliniendaten(
                    Kennliniendaten.Profil, Math.Round(f.A, 5), Math.Round(f.M, 4), r.Gwl, r.Gewiss, qTief, qHoch, r.Abfluss.Count, Math.Round(f.R2, 3),
                    kennwerte, anpassung, profile, null);
            }
        }

        // Rückfall: Strickler aus Sohlenbreite und Gefälle (v̄ = (k·√S)^0.6 · Q^0.4 / B^0.4, k ≈ 30)
        var s = Gefaelle(r.Laengsprofil, r.Gewiss);
        var b = r.Laengsprofil.Where(x => x.Sohlenbreite is > 0).OrderBy(x => Math.Abs(x.Gewiss - r.Gewiss)).Select(x => x.Sohlenbreite).FirstOrDefault();
        if (s is { } ss && b is { } bb)
        {
            var a = Math.Pow(30 * Math.Sqrt(ss), 0.6) / Math.Pow(bb, 0.4);
            const double m = 0.4;
            var qs = r.Abfluss.Values.Order().ToList();
            var kennwerte = QuantileKurz
                .Select(p => qs[Math.Min(qs.Count - 1, (int)Math.Floor(p * qs.Count))])
                .Select(q => new Kennpunkt(Math.Round(q), null, q > 0 ? Math.Round(q / (a * Math.Pow(q, m))) : null, Math.Round(a * Math.Pow(Math.Max(q, 0), m), 2)))
                .ToList();
            return new Kennliniendaten(
                Kennliniendaten.Strickler, Math.Round(a, 5), m, r.Gwl, r.Gewiss, qTief, qHoch, r.Abfluss.Count, null, kennwerte, [], profile, "strickler",
                Math.Round(bb), Math.Round(ss, 5));
        }

        return Kennliniendaten.Ohne("kein_profil", r.Gwl, r.Gewiss) with { AbflussTief = qTief, AbflussHoch = qHoch, Anzahl = r.Abfluss.Count };
    }
}
