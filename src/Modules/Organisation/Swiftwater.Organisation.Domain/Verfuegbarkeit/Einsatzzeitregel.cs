using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Verfuegbarkeit;

public enum RegelArt
{
    /// <summary>In diesen Zeiten kein Alarm.</summary>
    Ausgesetzt = 1,

    /// <summary>Hat eine Person solche Regeln, wird sie nur darin alarmiert.</summary>
    Einsatzzeit = 2,
}

/// <summary>Wochentage als Bitmaske, Montag zuerst.</summary>
[Flags]
public enum Wochentage
{
    Keine = 0,
    Montag = 1,
    Dienstag = 2,
    Mittwoch = 4,
    Donnerstag = 8,
    Freitag = 16,
    Samstag = 32,
    Sonntag = 64,
    Alle = 127,
}

/// <summary>
/// Regelmässige Einsatzzeit einer Person (EI-38): Wochentage und Uhrzeit von–bis (auch über Mitternacht) oder
/// ganzer Tag, ausgewertet in Zürcher Ortszeit. Wie Abwesenheiten je Konto, in allen oder gewählten Organisationen.
/// </summary>
[Mandantenuebergreifend("Gilt je Konto in allen oder ausgewählten Organisationen der Person")]
public sealed class Einsatzzeitregel : Entity<Guid>
{
    public const int MaxJePerson = 20;
    public const int BemerkungMaxLaenge = 200;

    private readonly List<Guid> _mandanten = [];

    private Einsatzzeitregel(Guid kontoId)
        : base(Guid.CreateVersion7()) => KontoId = kontoId;

    // Für EF Core
    private Einsatzzeitregel()
        : base(Guid.Empty)
    {
    }

    public Guid KontoId { get; private set; }

    public RegelArt Art { get; private set; }

    public Wochentage Tage { get; private set; }

    /// <summary>Beginn; leer zusammen mit <see cref="Bis"/> = ganzer Tag.</summary>
    public TimeOnly? Von { get; private set; }

    /// <summary>Ende; vor <see cref="Von"/> = über Mitternacht bis zum Folgetag.</summary>
    public TimeOnly? Bis { get; private set; }

    public string? Bemerkung { get; private set; }

    public IReadOnlyList<Guid> Mandanten => _mandanten;

    public bool GanzerTag => Von is null;

    public bool GiltIn(MandantId mandant) => _mandanten.Count == 0 || _mandanten.Contains(mandant.Wert);

    public bool NurIn(MandantId mandant) => _mandanten.Count == 1 && _mandanten[0] == mandant.Wert;

    public static Result<Einsatzzeitregel> Erfassen(Guid kontoId, RegelArt art, Wochentage tage, TimeOnly? von, TimeOnly? bis, string? bemerkung, IEnumerable<Guid> mandanten)
    {
        var regel = new Einsatzzeitregel(kontoId);
        var ergebnis = regel.Aendern(art, tage, von, bis, bemerkung, mandanten);
        return ergebnis.IstErfolg ? regel : ergebnis.Fehler;
    }

    public Result Aendern(RegelArt art, Wochentage tage, TimeOnly? von, TimeOnly? bis, string? bemerkung, IEnumerable<Guid> mandanten)
    {
        ArgumentNullException.ThrowIfNull(mandanten);
        if (!Enum.IsDefined(art))
        {
            return Fehler.Validierung("regel.art_ungueltig", "Unbekannte Art der Regel.");
        }

        if (tage == Wochentage.Keine || (tage & ~Wochentage.Alle) != 0)
        {
            return Fehler.Validierung("regel.tage_ungueltig", "Mindestens ein Wochentag ist nötig.");
        }

        if ((von is null) != (bis is null) || (von is not null && von == bis))
        {
            return Fehler.Validierung("regel.zeit_ungueltig", "Beginn und Ende angeben (verschieden) oder beide leer für den ganzen Tag.");
        }

        var text = string.IsNullOrWhiteSpace(bemerkung) ? null : bemerkung.Trim();
        if (text?.Length > BemerkungMaxLaenge)
        {
            return Fehler.Validierung("regel.bemerkung_zu_lang", $"Die Bemerkung ist höchstens {BemerkungMaxLaenge} Zeichen lang.");
        }

        Art = art;
        Tage = tage;
        Von = von;
        Bis = bis;
        Bemerkung = text;
        _mandanten.Clear();
        _mandanten.AddRange(mandanten.Distinct());
        return Result.Erfolg();
    }

    /// <summary>Ob die Regel zur Ortszeit <paramref name="ortszeit"/> greift.</summary>
    public bool Greift(DateTime ortszeit)
    {
        var zeit = TimeOnly.FromDateTime(ortszeit);
        if (Von is not { } von || Bis is not { } bis)
        {
            return HatTag(ortszeit.DayOfWeek);
        }

        if (von < bis)
        {
            return HatTag(ortszeit.DayOfWeek) && zeit >= von && zeit < bis;
        }

        // Über Mitternacht: am Tag ab «von», am Folgetag bis «bis»
        return (HatTag(ortszeit.DayOfWeek) && zeit >= von) || (HatTag(ortszeit.AddDays(-1).DayOfWeek) && zeit < bis);
    }

    public bool HatTag(DayOfWeek tag) => (Tage & Tag(tag)) != 0;

    public static Wochentage Tag(DayOfWeek tag) => tag switch
    {
        DayOfWeek.Monday => Wochentage.Montag,
        DayOfWeek.Tuesday => Wochentage.Dienstag,
        DayOfWeek.Wednesday => Wochentage.Mittwoch,
        DayOfWeek.Thursday => Wochentage.Donnerstag,
        DayOfWeek.Friday => Wochentage.Freitag,
        DayOfWeek.Saturday => Wochentage.Samstag,
        _ => Wochentage.Sonntag,
    };
}
