using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>Wie Einsatzkräfte ihre beendeten Einsätze unter «Meine Einsätze» sehen (LO-04).</summary>
public static class Einsichtsart
{
    public const string Aus = "aus";
    public const string Anonym = "anonym";
    public const string Vollstaendig = "vollstaendig";

    public static IReadOnlyList<string> Alle { get; } = [Aus, Anonym, Vollstaendig];
}

/// <summary>Knöpfe unter «Meine Einsätze» (LO-12); die Knöpfe des After Action Review wirken, sobald es das Review gibt.</summary>
public static class Einsichtsknopf
{
    public const string Log = "log";
    public const string Replay = "replay";
    public const string Review = "aar";
    public const string ReviewWord = "aar_word";
    public const string ReviewPdf = "aar_pdf";

    public static IReadOnlyList<string> Alle { get; } = [Log, Replay, Review, ReviewWord, ReviewPdf];
}

/// <summary>Einstellung «Meine Einsätze» der Organisation (LO-04, LO-12); fehlt sie, gilt <see cref="Standard"/>.</summary>
public sealed class Einsichtseinstellung : Entity<Guid>, IMandantGebunden
{
    private readonly List<string> _knoepfe = [];

    private Einsichtseinstellung(Guid id)
        : base(id)
    {
        Art = Einsichtsart.Anonym;
    }

    // Für EF Core
    private Einsichtseinstellung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Art { get; private set; }

    public IReadOnlyList<string> Knoepfe => _knoepfe;

    /// <summary>Anonym mit allen Knöpfen, wie bisher.</summary>
    public static Einsichtseinstellung Standard()
    {
        var e = new Einsichtseinstellung(Guid.CreateVersion7());
        e._knoepfe.AddRange(Einsichtsknopf.Alle);
        return e;
    }

    public bool Zeigt(string knopf) => Art != Einsichtsart.Aus && _knoepfe.Contains(knopf);

    public Result Setzen(string? art, IEnumerable<string>? knoepfe)
    {
        if (art is null || !Einsichtsart.Alle.Contains(art))
        {
            return Fehler.Validierung("einsicht.art_ungueltig", "Unbekannte Art der Einsicht.");
        }

        var liste = (knoepfe ?? []).Distinct().ToList();
        if (liste.Any(k => !Einsichtsknopf.Alle.Contains(k)))
        {
            return Fehler.Validierung("einsicht.knopf_ungueltig", "Unbekannter Knopf.");
        }

        Art = art;
        _knoepfe.Clear();
        _knoepfe.AddRange(Einsichtsknopf.Alle.Where(liste.Contains));
        return Result.Erfolg();
    }
}
