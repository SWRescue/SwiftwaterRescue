using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Verfuegbarkeit;

/// <summary>Grund, warum eine Person gerade nicht einsatzfähig ist.</summary>
public enum NichtEinsatzfaehigGrund
{
    Abwesend = 1,
    Ausgesetzt = 2,
    RegelAusgesetzt = 3,
    AusserhalbEinsatzzeit = 4,
}

/// <summary>
/// Stand der Einsatzfähigkeit einer Person in einer Organisation (EI-19, EI-38): Abwesenheiten und Regeln wirken
/// gleich, nämlich kein Alarm und kein Aufgebot. Regeln gelten in Zürcher Ortszeit.
/// </summary>
public static class Einsatzfaehigkeit
{
    public static TimeZoneInfo Zeitzone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    public static DateTime Ortszeit(DateTimeOffset zeitpunkt) => TimeZoneInfo.ConvertTime(zeitpunkt, Zeitzone).DateTime;

    /// <summary>null = einsatzfähig, sonst der Grund.</summary>
    public static NichtEinsatzfaehigGrund? Pruefen(
        MandantId mandant, DateTimeOffset jetzt, IEnumerable<Abwesenheit> abwesenheiten, IEnumerable<Einsatzzeitregel> regeln)
    {
        ArgumentNullException.ThrowIfNull(abwesenheiten);
        ArgumentNullException.ThrowIfNull(regeln);
        if (abwesenheiten.FirstOrDefault(a => a.GiltIn(mandant) && a.IstAktiv(jetzt)) is { } abwesenheit)
        {
            return abwesenheit.Art == AbwesenheitArt.Ausgesetzt ? NichtEinsatzfaehigGrund.Ausgesetzt : NichtEinsatzfaehigGrund.Abwesend;
        }

        var ortszeit = Ortszeit(jetzt);
        var gueltig = regeln.Where(r => r.GiltIn(mandant)).ToList();
        if (gueltig.Any(r => r.Art == RegelArt.Ausgesetzt && r.Greift(ortszeit)))
        {
            return NichtEinsatzfaehigGrund.RegelAusgesetzt;
        }

        var einsatzzeiten = gueltig.Where(r => r.Art == RegelArt.Einsatzzeit).ToList();
        return einsatzzeiten.Count > 0 && !einsatzzeiten.Any(r => r.Greift(ortszeit)) ? NichtEinsatzfaehigGrund.AusserhalbEinsatzzeit : null;
    }

    /// <summary>
    /// Bis wann der Stand gilt: erster Zeitpunkt innert acht Tagen, an dem die Person wieder einsatzfähig ist;
    /// null = bis auf Weiteres (oder länger als acht Tage).
    /// </summary>
    public static DateTimeOffset? Bis(MandantId mandant, DateTimeOffset jetzt, IReadOnlyCollection<Abwesenheit> abwesenheiten, IReadOnlyCollection<Einsatzzeitregel> regeln)
    {
        ArgumentNullException.ThrowIfNull(abwesenheiten);
        ArgumentNullException.ThrowIfNull(regeln);
        if (Pruefen(mandant, jetzt, abwesenheiten, regeln) is null)
        {
            return null;
        }

        var grenze = jetzt.AddDays(8);
        var kandidaten = new SortedSet<DateTimeOffset>(abwesenheiten.Where(a => a.GiltIn(mandant) && a.Bis is { } b && b > jetzt && b < grenze).Select(a => a.Bis!.Value));
        var heute = Ortszeit(jetzt).Date;
        foreach (var regel in regeln.Where(r => r.GiltIn(mandant)))
        {
            for (var tag = -1; tag <= 8; tag++)
            {
                var datum = heute.AddDays(tag);
                foreach (var zeit in new[] { regel.Von ?? TimeOnly.MinValue, regel.Bis ?? TimeOnly.MinValue })
                {
                    if (Utc(datum.Add(zeit.ToTimeSpan())) is { } punkt && punkt > jetzt && punkt < grenze)
                    {
                        kandidaten.Add(punkt);
                    }
                }
            }
        }

        return kandidaten.Cast<DateTimeOffset?>().FirstOrDefault(k => Pruefen(mandant, k!.Value, abwesenheiten, regeln) is null);
    }

    private static DateTimeOffset? Utc(DateTime ortszeit)
    {
        var lokal = DateTime.SpecifyKind(ortszeit, DateTimeKind.Unspecified);
        return Zeitzone.IsInvalidTime(lokal) ? null : new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(lokal, Zeitzone), TimeSpan.Zero);
    }
}
