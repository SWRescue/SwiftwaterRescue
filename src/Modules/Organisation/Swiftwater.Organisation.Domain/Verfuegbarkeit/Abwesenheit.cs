using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Verfuegbarkeit;

public enum AbwesenheitArt
{
    /// <summary>Abwesend, z. B. Ferien.</summary>
    Abwesend = 1,

    /// <summary>Einsatzfähigkeit vorübergehend ausgesetzt; wirkt gleich wie abwesend (EI-19).</summary>
    Ausgesetzt = 2,
}

/// <summary>
/// Abwesenheit einer Person (EI-19): von–bis oder bis auf Weiteres. Gehört dem Konto und gilt in allen seinen
/// Organisationen oder nur in den gewählten (Entscheid des Auftraggebers vom 07.12.2026).
/// </summary>
[Mandantenuebergreifend("Gilt je Konto in allen oder ausgewählten Organisationen der Person")]
public sealed class Abwesenheit : Entity<Guid>
{
    public const int BemerkungMaxLaenge = 500;

    private readonly List<Guid> _mandanten = [];

    private Abwesenheit(Guid kontoId, Guid erfasstVon, DateTimeOffset jetzt)
        : base(Guid.CreateVersion7())
    {
        KontoId = kontoId;
        ErfasstVon = erfasstVon;
        ErfasstAm = jetzt;
    }

    // Für EF Core
    private Abwesenheit()
        : base(Guid.Empty)
    {
    }

    public Guid KontoId { get; private set; }

    public AbwesenheitArt Art { get; private set; }

    public DateTimeOffset Von { get; private set; }

    /// <summary>Ende; leer = bis auf Weiteres.</summary>
    public DateTimeOffset? Bis { get; private set; }

    public string? Bemerkung { get; private set; }

    /// <summary>Organisationen, in denen sie gilt; leer = in allen.</summary>
    public IReadOnlyList<Guid> Mandanten => _mandanten;

    public Guid ErfasstVon { get; private set; }

    public DateTimeOffset ErfasstAm { get; private set; }

    public bool GiltIn(MandantId mandant) => _mandanten.Count == 0 || _mandanten.Contains(mandant.Wert);

    /// <summary>Gilt nur in genau dieser Organisation; nur dann darf deren Verwaltung sie ändern (ADR 0017).</summary>
    public bool NurIn(MandantId mandant) => _mandanten.Count == 1 && _mandanten[0] == mandant.Wert;

    public bool IstAktiv(DateTimeOffset zeitpunkt) => Von <= zeitpunkt && (Bis is null || Bis > zeitpunkt);

    public bool Ueberschneidet(DateTimeOffset von, DateTimeOffset bis) => Von < bis && (Bis is null || Bis > von);

    public static Result<Abwesenheit> Erfassen(
        Guid kontoId, Guid erfasstVon, AbwesenheitArt art, DateTimeOffset von, DateTimeOffset? bis, string? bemerkung, IEnumerable<Guid> mandanten, DateTimeOffset jetzt)
    {
        var abwesenheit = new Abwesenheit(kontoId, erfasstVon, jetzt);
        var ergebnis = abwesenheit.Aendern(art, von, bis, bemerkung, mandanten);
        return ergebnis.IstErfolg ? abwesenheit : ergebnis.Fehler;
    }

    public Result Aendern(AbwesenheitArt art, DateTimeOffset von, DateTimeOffset? bis, string? bemerkung, IEnumerable<Guid> mandanten)
    {
        ArgumentNullException.ThrowIfNull(mandanten);
        if (!Enum.IsDefined(art))
        {
            return Fehler.Validierung("abwesenheit.art_ungueltig", "Unbekannte Art der Abwesenheit.");
        }

        if (bis is { } ende && ende <= von)
        {
            return Fehler.Validierung("abwesenheit.zeitraum_ungueltig", "Das Ende muss nach dem Beginn liegen.");
        }

        var text = string.IsNullOrWhiteSpace(bemerkung) ? null : bemerkung.Trim();
        if (text?.Length > BemerkungMaxLaenge)
        {
            return Fehler.Validierung("abwesenheit.bemerkung_zu_lang", $"Die Bemerkung ist höchstens {BemerkungMaxLaenge} Zeichen lang.");
        }

        Art = art;
        Von = von;
        Bis = bis;
        Bemerkung = text;
        _mandanten.Clear();
        _mandanten.AddRange(mandanten.Distinct());
        return Result.Erfolg();
    }

    /// <summary>Jetzt beenden (EI-20); eine künftige Abwesenheit fällt damit weg.</summary>
    public void Beenden(DateTimeOffset jetzt) => Bis = jetzt < Von ? Von : jetzt;
}
