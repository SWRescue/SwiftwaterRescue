using Swiftwater.SharedKernel;

namespace Swiftwater.Sicherheit.Domain;

/// <summary>Luftlinie zwischen zwei Punkten.</summary>
public static class Ort
{
    /// <summary>Distanz in Metern (Haversine).</summary>
    public static double Distanz(double breite1, double laenge1, double breite2, double laenge2)
    {
        const double r = 6_371_000;
        var dB = (breite2 - breite1) * Math.PI / 180;
        var dL = (laenge2 - laenge1) * Math.PI / 180;
        var a = Math.Pow(Math.Sin(dB / 2), 2) + (Math.Cos(breite1 * Math.PI / 180) * Math.Cos(breite2 * Math.PI / 180) * Math.Pow(Math.Sin(dL / 2), 2));
        return 2 * r * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

/// <summary>Eine Einsatzkraft für die Regeln (aus dem Einsatz-Kern).</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Leitung">Hat Rechte der Einsatzleitung.</param>
/// <param name="Breite">Letzter Standort.</param>
/// <param name="Laenge">Letzter Standort.</param>
public sealed record Kraft(Guid KontoId, bool Leitung, double? Breite, double? Laenge);

/// <summary>Empfänger eines Notrufs (SO-02).</summary>
public static class Notrufregel
{
    /// <summary>
    /// «leitung»: nur die Einsatzleitung; «alle»: alle Teilnehmenden; «nahe»: Einsatzleitung und Teilnehmende im Umkreis
    /// (alle, wenn der Notruf oder die Person keinen Standort hat). Nie die auslösende Person.
    /// </summary>
    public static IReadOnlyList<Guid> Empfaenger(Notrufvorgaben v, Notruf notruf, IEnumerable<Kraft> kraefte) =>
        [.. kraefte.Where(k => k.KontoId != notruf.KontoId && Erreicht(v, notruf, k)).Select(k => k.KontoId).Distinct()];

    private static bool Erreicht(Notrufvorgaben v, Notruf n, Kraft k) => v.Empfaenger switch
    {
        "leitung" => k.Leitung,
        "alle" => true,
        _ => k.Leitung || n.Breite is not { } b || n.Laenge is not { } l || k.Breite is not { } kb || k.Laenge is not { } kl
            || Ort.Distanz(b, l, kb, kl) <= v.UmkreisKm * 1000,
    };
}

/// <summary>Regeln der Wasserzeit.</summary>
public static class Wasserzeitregel
{
    public static readonly Fehler Ungueltig = Fehler.Validierung("sicherheit.kaelteschutz", "Diesen Kälteschutz gibt es nicht.");

    /// <summary>Vorrang: im Einsatz gesetzt, persönliche Vorgabe, zuletzt verwendet, Vorgabe der Organisation (WZT-02).</summary>
    public static string Kaelteschutz(Wasserzeitvorgaben v, string? imEinsatz, Kaelteschutzvorgabe? person)
    {
        foreach (var k in new[] { imEinsatz, person?.Vorgabe, person?.Zuletzt })
        {
            if (k is not null && v.Angeboten.Contains(k))
            {
                return k;
            }
        }

        return v.Standard;
    }
}

/// <summary>Wer vom Totmann überwacht wird (TM-01).</summary>
public static class Totmannregel
{
    /// <summary>Grund der Überwachung oder null: nur wer den Standort teilt.</summary>
    public static string? Grund(Totmannvorgaben v, Guid? spezialrolle, Guid einrueckoption, bool standortTeilen, bool wasserzeitLaeuft)
    {
        if (!standortTeilen)
        {
            return null;
        }

        if (spezialrolle is { } r && v.Rollen.Contains(r))
        {
            return "rolle";
        }

        if (v.Optionen.Contains(einrueckoption))
        {
            return "option";
        }

        return v.Wasser && wasserzeitLaeuft ? "wasser" : null;
    }
}
