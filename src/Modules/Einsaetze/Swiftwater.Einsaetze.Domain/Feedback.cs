using System.Text.Json;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>
/// Anfrage nach Einsatzfeedback (LO-17): eine je Einsatz. Gefragt sind die Teilnehmenden; offen bis zur Frist oder bis
/// zum Abschliessen. Erneut anfordern erinnert alle ohne Antwort, setzt eine neue Frist und öffnet wieder.
/// </summary>
public sealed class Feedbackanfrage : Entity<Guid>, IMandantGebunden
{
    public const int TageMin = 1;
    public const int TageMax = 90;
    public const int MitteilungMaxLaenge = 500;

    public static readonly Fehler FristUngueltig = Fehler.Validierung("feedback.frist_ungueltig", $"Frist: {TageMin} bis {TageMax} Tage.");

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private Feedbackanfrage(Guid einsatzId)
        : base(Guid.CreateVersion7())
    {
        EinsatzId = einsatzId;
        GefragteJson = "[]";
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    /// <summary>Person, die angefordert hat; leer bei automatischer Anforderung oder nach dem Lösen der Teilnahmen.</summary>
    public Guid? ErstelltVon { get; private set; }

    public DateTimeOffset Bis { get; private set; }

    public string? Mitteilung { get; private set; }

    public string GefragteJson { get; private set; }

    public DateTimeOffset? Geschlossen { get; private set; }

    public DateTimeOffset? Erinnert { get; private set; }

    public IReadOnlyList<Guid> Gefragte => JsonSerializer.Deserialize<List<Guid>>(GefragteJson, Json) ?? [];

    public bool Offen(DateTimeOffset jetzt) => Geschlossen is null && Bis > jetzt;

    public static Result<Feedbackanfrage> Neu(Guid einsatzId, IReadOnlyCollection<Guid> gefragte, int tage, string? mitteilung, Guid? von, DateTimeOffset jetzt)
    {
        var a = new Feedbackanfrage(einsatzId) { Erstellt = jetzt, ErstelltVon = von };
        var r = a.Setzen(gefragte, tage, mitteilung, jetzt);
        return r.IstErfolg ? a : r.Fehler;
    }

    /// <summary>Erneut anfordern: Gefragte ergänzen, neue Frist, wieder offen.</summary>
    public Result Erinnern(IReadOnlyCollection<Guid> gefragte, int tage, string? mitteilung, DateTimeOffset jetzt)
    {
        var r = Setzen([.. Gefragte.Union(gefragte)], tage, mitteilung, jetzt);
        if (r.IstErfolg)
        {
            Erinnert = jetzt;
        }

        return r;
    }

    public void Schliessen(DateTimeOffset jetzt) => Geschlossen ??= jetzt;

    /// <summary>Stufe «Freitexte» (LO-20): Mitteilung entfernen und schliessen.</summary>
    public void FreitexteEntfernen(DateTimeOffset jetzt)
    {
        Mitteilung = null;
        Schliessen(jetzt);
    }

    /// <summary>Stufe «Teilnahmen» (LO-20): kein Bezug mehr zu Konten.</summary>
    public void VomKontoLoesen()
    {
        GefragteJson = "[]";
        ErstelltVon = null;
    }

    private Result Setzen(IReadOnlyCollection<Guid> gefragte, int tage, string? mitteilung, DateTimeOffset jetzt)
    {
        if (tage is < TageMin or > TageMax)
        {
            return FristUngueltig;
        }

        mitteilung = string.IsNullOrWhiteSpace(mitteilung) ? null : mitteilung.Trim();
        if (mitteilung?.Length > MitteilungMaxLaenge)
        {
            return Fehler.Validierung("feedback.mitteilung_ungueltig", $"Die Mitteilung hat höchstens {MitteilungMaxLaenge} Zeichen.");
        }

        GefragteJson = JsonSerializer.Serialize(gefragte.Distinct().ToList(), Json);
        Bis = jetzt.AddDays(tage);
        Mitteilung = mitteilung;
        Geschlossen = null;
        return Result.Erfolg();
    }
}

/// <summary>Antwort einer Person auf das Einsatzfeedback (LO-17); Werte je Fragekennung.</summary>
public sealed class Feedbackantwort : Entity<Guid>, IMandantGebunden
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private Feedbackantwort(Guid einsatzId, Guid? kontoId)
        : base(Guid.CreateVersion7())
    {
        EinsatzId = einsatzId;
        KontoId = kontoId;
        WerteJson = "{}";
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    /// <summary>Konto; leer nach der Stufe «Teilnahmen lösen».</summary>
    public Guid? KontoId { get; private set; }

    public string WerteJson { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public DateTimeOffset Geaendert { get; private set; }

    public IReadOnlyDictionary<string, string> Werte => JsonSerializer.Deserialize<Dictionary<string, string>>(WerteJson, Json) ?? [];

    public static Result<Feedbackantwort> Neu(Guid einsatzId, Guid kontoId, IReadOnlyDictionary<string, string?> werte, IReadOnlyList<Reviewfeld> fragen, DateTimeOffset jetzt)
    {
        var a = new Feedbackantwort(einsatzId, kontoId) { Erstellt = jetzt };
        var r = a.Setzen(werte, fragen, jetzt);
        return r.IstErfolg ? a : r.Fehler;
    }

    /// <summary>Ersetzt die Antwort: nur Fragen der Einrichtung, geprüft je Art, mindestens eine beantwortet.</summary>
    public Result Setzen(IReadOnlyDictionary<string, string?> werte, IReadOnlyList<Reviewfeld> fragen, DateTimeOffset jetzt)
    {
        ArgumentNullException.ThrowIfNull(werte);
        ArgumentNullException.ThrowIfNull(fragen);
        var neu = new Dictionary<string, string>();
        foreach (var f in fragen.Where(f => Reviewfeldarten.HatWert(f.Art)))
        {
            var wert = werte.GetValueOrDefault(f.Id)?.Trim();
            if (string.IsNullOrEmpty(wert) || (f.Art == Reviewfeldarten.JaNein && wert == "0"))
            {
                continue;
            }

            if (!Reviewfeldarten.WertGueltig(f, wert))
            {
                return Fehler.Validierung("feedback.wert_ungueltig", $"Ungültiger Wert bei «{f.Bezeichnung}».");
            }

            neu[f.Id] = wert;
        }

        if (neu.Count == 0)
        {
            return Fehler.Validierung("feedback.leer", "Bitte mindestens eine Frage beantworten.");
        }

        WerteJson = JsonSerializer.Serialize(neu, Json);
        Geaendert = jetzt;
        return Result.Erfolg();
    }

    public void VomKontoLoesen() => KontoId = null;
}
