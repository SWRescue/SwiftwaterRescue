using System.Globalization;
using Swiftwater.SharedKernel;

namespace Swiftwater.Umwelt.Domain;

/// <summary>Abfluss zu einer Zeit; Tief und Hoch = Spanne der Vorhersage, leer = gemessen.</summary>
public sealed record Abflusspunkt(DateTimeOffset Zeit, double Abfluss, double? Tief, double? Hoch);

/// <summary>Abflussvorhersage des BAFU: Median mit Spanne (Min./Max.) und Ausgabezeit.</summary>
public sealed record BafuVorhersage(DateTimeOffset Ausgabe, IReadOnlyList<Abflusspunkt> Werte);

/// <summary>
/// Abfluss einer Station von −12 h bis +96 h (PA-09): gemessene Stundenwerte, dann die BAFU-Vorhersage, an den letzten Messwert
/// angeglichen (Abweichung über 12 h auslaufend). Ohne Vorhersage endet die Reihe beim letzten Messwert: der Abfluss bleibt.
/// </summary>
/// <param name="Abfluss">Letzter Messwert (m³/s).</param>
/// <param name="Zeit">Zeit des letzten Messwerts.</param>
/// <param name="Reihe">Stündliche Werte.</param>
/// <param name="VorhersageAusgabe">Ausgabe der BAFU-Vorhersage, leer = keine.</param>
/// <param name="VorhersageMax">Höchster Median der Vorhersage.</param>
public sealed record Abflussverlauf(double Abfluss, DateTimeOffset Zeit, IReadOnlyList<Abflusspunkt> Reihe, DateTimeOffset? VorhersageAusgabe, double? VorhersageMax)
{
    public const int StundenVorher = 12;
    public const int StundenNachher = 96;

    public static Abflussverlauf Bilden(double q0, DateTimeOffset t0, IReadOnlyDictionary<DateTimeOffset, double> stunden, BafuVorhersage? vorhersage)
    {
        var reihe = stunden.Where(x => x.Key < t0 && x.Key >= t0.AddHours(-StundenVorher - 1)).OrderBy(x => x.Key)
            .Select(x => new Abflusspunkt(x.Key, Math.Round(x.Value, 1), null, null)).ToList();
        reihe.Add(new Abflusspunkt(t0, Math.Round(q0, 1), null, null));
        if (vorhersage is { Werte.Count: > 0 } fc)
        {
            var h0 = new DateTimeOffset(t0.Year, t0.Month, t0.Day, t0.Hour, 0, 0, t0.Offset);
            var letzter = q0;
            double? versatz = null;
            for (var h = 1; h <= StundenNachher; h++)
            {
                var t = h0.AddHours(h);
                var p = fc.Werte.FirstOrDefault(x => Math.Abs((x.Zeit - t).TotalMinutes) <= 30) ?? fc.Werte.LastOrDefault(x => x.Zeit <= t);
                if (p is null || p.Zeit < t.AddHours(-2))
                {
                    break;
                }

                versatz ??= letzter - p.Abfluss;
                var w = Math.Max(0, 1 - (h / 12.0));
                var q = p.Abfluss + (versatz.Value * w);
                var tief = Math.Min(q, (p.Tief ?? p.Abfluss) + (versatz.Value * w));
                var hoch = Math.Max(q, (p.Hoch ?? p.Abfluss) + (versatz.Value * w));
                letzter = q;
                reihe.Add(new Abflusspunkt(t, Math.Round(Math.Max(0, q), 1), Math.Round(Math.Max(0, tief), 1), Math.Round(Math.Max(0, hoch), 1)));
            }
        }

        return new Abflussverlauf(
            Math.Round(q0, 1),
            t0,
            reihe,
            vorhersage?.Ausgabe,
            vorhersage is { Werte.Count: > 0 } v ? Math.Round(v.Werte.Max(x => x.Abfluss), 1) : null);
    }

    /// <summary>Wert nach <paramref name="stunden"/> Stunden ab dem letzten Messwert: (Abfluss, Tief, Hoch); nach dem Ende der Reihe bleibt der letzte Wert.</summary>
    public (double Abfluss, double Tief, double Hoch)? Nach(int stunden)
    {
        var t = Zeit.AddHours(stunden).AddMinutes(30);
        return Reihe.LastOrDefault(x => x.Zeit <= t) is { } p ? (p.Abfluss, p.Tief ?? p.Abfluss, p.Hoch ?? p.Abfluss) : null;
    }
}

/// <summary>Schwellen der Meldungen zur Fliessgeschwindigkeit (PA-10).</summary>
/// <param name="Faktoren">Faktoren der Drift.</param>
/// <param name="AbweichungProzent">Abweichung vom eingestellten Wert in %.</param>
/// <param name="MindestKmh">Abweichung mindestens in km/h.</param>
/// <param name="HorizontH">Horizont in Stunden.</param>
/// <param name="AbflussanstiegProzent">Änderung des Abflusses in 3 h in %.</param>
/// <param name="Gefahrenstufe">Höhere Gefahrenstufe melden.</param>
/// <param name="NeueVorhersage">Neue BAFU-Vorhersage mit deutlich höherem Abfluss melden.</param>
public sealed record Meldeschwellen(Driftfaktoren Faktoren, double AbweichungProzent, double MindestKmh, int HorizontH, double AbflussanstiegProzent, bool Gefahrenstufe, bool NeueVorhersage);

/// <summary>Eine Meldung zur Fliessgeschwindigkeit.</summary>
/// <param name="Art">abweichung, abfluss, gefahrenstufe oder vorhersage.</param>
/// <param name="Zeit">Zeitpunkt.</param>
/// <param name="Titel">Titel der Benachrichtigung.</param>
/// <param name="Text">Text für Log und Benachrichtigung.</param>
public sealed record Fliessmeldung(string Art, DateTimeOffset Zeit, string Titel, string Text);

/// <summary>Zustand der Meldungen eines Einsatzes.</summary>
public sealed class Fliesszustand
{
    /// <summary>Höchstens eine Meldung je Art in diesem Abstand.</summary>
    public static readonly TimeSpan Sperre = TimeSpan.FromHours(1);

    public Dictionary<string, DateTimeOffset> Letzte { get; set; } = [];

    public DateTimeOffset? VorhersageAusgabe { get; set; }

    public double? VorhersageMax { get; set; }

    public Fliessmeldung? Neueste { get; set; }

    /// <summary>Meldung übernehmen, wenn die Art in der letzten Stunde nicht gemeldet wurde.</summary>
    public bool Annehmen(Fliessmeldung m)
    {
        if (Letzte.TryGetValue(m.Art, out var t) && m.Zeit - t < Sperre)
        {
            return false;
        }

        Letzte[m.Art] = m.Zeit;
        Neueste = m;
        return true;
    }
}

/// <summary>Meldungen zur Fliessgeschwindigkeit eines Einsatzes (PA-10); eine Zeile je Einsatz.</summary>
public sealed class Fliessueberwachung : Entity<Guid>, IMandantGebunden
{
    public static readonly TimeSpan Abstand = TimeSpan.FromMinutes(5);

    private Fliessueberwachung(Guid id, Guid einsatzId)
        : base(id) => EinsatzId = einsatzId;

    // Für EF Core
    private Fliessueberwachung()
        : this(Guid.Empty, Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public DateTimeOffset? Geprueft { get; private set; }

    public Fliesszustand Zustand { get; private set; } = new();

    public static Fliessueberwachung Neu(Guid einsatzId) => new(Guid.CreateVersion7(), einsatzId);

    public bool Faellig(DateTimeOffset jetzt) => Geprueft is not { } g || jetzt - g >= Abstand;

    public void Pruefung(DateTimeOffset jetzt) => Geprueft = jetzt;
}

/// <summary>Prüft die Vorhersage auf relevante Veränderungen (PA-10). Texte Deutsch wie die übrigen Systemmeldungen.</summary>
public static class Fliessmeldungen
{
    /// <summary>
    /// Grösste Abweichung der Drift (Mitte) vom eingestellten Wert im Horizont, nur wenn relevant (Abweichung in % und mindestens in km/h).
    /// </summary>
    public static (int Stunden, Driftspanne Drift, double Abfluss)? Groesste(double? a, double? m, Abflussverlauf v, double eingestellt, Meldeschwellen s)
    {
        (double Abweichung, int H, Driftspanne D, double Q)? groesste = null;
        for (var h = 1; h <= s.HorizontH; h++)
        {
            if (v.Nach(h) is not { } x || Fliessrechnung.Drift(a, m, x.Abfluss, s.Faktoren, x.Tief, x.Hoch) is not { } d)
            {
                break;
            }

            var ab = Math.Abs(d.Mitte - eingestellt);
            if (groesste is null || ab > groesste.Value.Abweichung)
            {
                groesste = (ab, h, d, x.Abfluss);
            }
        }

        return groesste is { } g && eingestellt > 0 && g.Abweichung >= eingestellt * s.AbweichungProzent / 100 && g.Abweichung >= s.MindestKmh / 3.6
            ? (g.H, g.D, g.Q)
            : null;
    }

    /// <summary>Neue Meldungen; der Zustand merkt sich die Vorhersage (für «neue Vorhersage»), die Sperre je Art prüft der Aufrufer.</summary>
    public static IReadOnlyList<Fliessmeldung> Pruefen(
        string ort,
        double? a,
        double? m,
        Abflussverlauf v,
        double? eingestellt,
        int? stufeJetzt,
        IReadOnlyList<double>? schwellen,
        Meldeschwellen s,
        Fliesszustand z,
        DateTimeOffset jetzt)
    {
        var c = CultureInfo.InvariantCulture;
        var neu = new List<Fliessmeldung>();
        var q0 = v.Abfluss;
        var quelle = v.VorhersageAusgabe is null ? string.Empty : ", BAFU-Vorhersage";
        if (eingestellt is { } e && Groesste(a, m, v, e, s) is { } g)
        {
            var richtung = g.Abfluss > q0 ? "steigt" : "sinkt";
            neu.Add(new Fliessmeldung(
                "abweichung",
                jetzt,
                "Fliessgeschwindigkeit: deutliche Änderung erwartet",
                string.Create(c, $"{ort}: in {g.Stunden} h {Spanne(g.Drift)} statt eingestellt {Tempo(e)} (Abfluss {richtung} von {q0:0} auf {g.Abfluss:0} m³/s{quelle}).")));
        }

        if (q0 > 0 && v.Nach(3) is { } x3 && Math.Abs(x3.Abfluss - q0) / q0 * 100 >= s.AbflussanstiegProzent)
        {
            var prozent = (x3.Abfluss - q0) / q0 * 100;
            neu.Add(new Fliessmeldung(
                "abfluss",
                jetzt,
                "Abfluss ändert sich stark",
                string.Create(c, $"{ort}: Abfluss in 3 h {x3.Abfluss:0} statt {q0:0} m³/s ({(prozent > 0 ? "+" : string.Empty)}{prozent:0} %).")));
        }

        if (s.Gefahrenstufe && schwellen is { Count: > 0 } && v.VorhersageAusgabe is not null)
        {
            var max = v.Reihe.Where(p => p.Zeit > v.Zeit).Select(p => p.Abfluss).DefaultIfEmpty(0).Max();
            var stufe = 1;
            for (var i = 0; i < schwellen.Count; i++)
            {
                if (max >= schwellen[i])
                {
                    stufe = i + 2;
                }
            }

            var jetztStufe = stufeJetzt ?? 1;
            if (stufe > jetztStufe)
            {
                neu.Add(new Fliessmeldung(
                    "gefahrenstufe",
                    jetzt,
                    "Höhere Gefahrenstufe vorhergesagt",
                    string.Create(c, $"{ort}: Gefahrenstufe {stufe} erwartet (jetzt {jetztStufe}).")));
            }
        }

        if (v.VorhersageAusgabe is { } ausgabe && v.VorhersageMax is { } vmax && z.VorhersageAusgabe != ausgabe)
        {
            var alt = z.VorhersageMax;
            var hatteAlte = z.VorhersageAusgabe is not null;
            z.VorhersageAusgabe = ausgabe;
            z.VorhersageMax = vmax;
            if (s.NeueVorhersage && hatteAlte && alt is > 0 && vmax >= alt.Value * 1.2)
            {
                neu.Add(new Fliessmeldung(
                    "vorhersage",
                    jetzt,
                    "Neue BAFU-Vorhersage",
                    string.Create(c, $"{ort}: neue Vorhersage mit höherem Abfluss (höchstens {vmax:0} statt {alt.Value:0} m³/s).")));
            }
        }

        return neu;
    }

    internal static string Tempo(double ms) => string.Create(CultureInfo.InvariantCulture, $"{ms:0.0} m/s ({ms * 3.6:0.0} km/h)");

    internal static string Spanne(Driftspanne d) =>
        string.Create(CultureInfo.InvariantCulture, $"{d.Tief:0.0}–{d.Hoch:0.0} m/s ({d.Tief * 3.6:0.0}–{d.Hoch * 3.6:0.0} km/h)");
}
