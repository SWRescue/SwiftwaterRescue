using System.Globalization;
using System.Text.Json;
using Swiftwater.SharedKernel;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>Arten der Felder eines After Action Review (LO-13).</summary>
public static class Reviewfeldarten
{
    public const string Zwischentitel = "head";
    public const string Text = "text";
    public const string Mehrzeilig = "area";
    public const string Datum = "date";
    public const string Uhrzeit = "time";
    public const string Zahl = "number";
    public const string Auswahl = "select";
    public const string JaNein = "check";
    public const string Bilder = "img";

    public static IReadOnlyList<string> Alle { get; } = [Zwischentitel, Text, Mehrzeilig, Datum, Uhrzeit, Zahl, Auswahl, JaNein, Bilder];

    /// <summary>Arten der Fragen des Einsatzfeedbacks: wie im Review, ohne Bilder (LO-18).</summary>
    public static IReadOnlyList<string> Feedback { get; } = [Zwischentitel, Text, Mehrzeilig, Datum, Uhrzeit, Zahl, Auswahl, JaNein];

    /// <summary>Prüft einen Wert nach der Art des Feldes.</summary>
    public static bool WertGueltig(Reviewfeld f, string wert) => f.Art switch
    {
        Text => wert.Length <= Review.TextMaxLaenge && !wert.Contains('\n', StringComparison.Ordinal),
        Mehrzeilig => wert.Length <= Review.MehrzeiligMaxLaenge,
        Datum => DateOnly.TryParseExact(wert, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        Uhrzeit => TimeOnly.TryParseExact(wert, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        Zahl => wert.Length <= 30 && double.TryParse(wert, NumberStyles.Float, CultureInfo.InvariantCulture, out var z) && double.IsFinite(z),
        Auswahl => f.Optionen?.Contains(wert) == true,
        JaNein => wert is "1",
        _ => false,
    };

    /// <summary>Arten ohne eigenen Wert (Zwischentitel, Bilder).</summary>
    public static bool HatWert(string art) => art is not (Zwischentitel or Bilder);
}

/// <summary>Abschnitte, die das Review aus dem Einsatz übernimmt; gelten für Ansicht, Word und PDF (LO-13).</summary>
public static class Reviewabschnitte
{
    public const string Einsatz = "inc";
    public const string Einsatzkraefte = "people";
    public const string Rettlinge = "res";
    public const string Externe = "ext";
    public const string Feedback = "fb";
    public const string Log = "log";
    public const string Wasserzeiten = "wt";
    public const string Checklisten = "chk";

    /// <summary>Statusverlauf der Einsatzkräfte (ST-11).</summary>
    public const string Statusverlauf = "st";

    public static IReadOnlyList<string> Alle { get; } = [Einsatz, Einsatzkraefte, Rettlinge, Externe, Wasserzeiten, Statusverlauf, Checklisten, Feedback, Log];

    /// <summary>Standard: alle ausser dem Einsatzlog.</summary>
    public static IReadOnlyList<string> Standard { get; } = [Einsatz, Einsatzkraefte, Rettlinge, Externe, Wasserzeiten, Statusverlauf, Checklisten, Feedback];
}

/// <summary>Zustand eines Review.</summary>
public static class Reviewstatus
{
    public const int InArbeit = 0;
    public const int Freigegeben = 1;
    public const int NichtRelevant = 2;

    public static bool Gueltig(int status) => status is InArbeit or Freigegeben or NichtRelevant;

    /// <summary>Kurzname für die erlaubten Dokumente (<c>wip</c>, <c>rel</c>, <c>nr</c>); «noch kein Review» zählt als in Arbeit.</summary>
    public static string Kurz(int? status) => status switch
    {
        Freigegeben => "rel",
        NichtRelevant => "nr",
        _ => "wip",
    };
}

/// <summary>Formate zum Herunterladen.</summary>
public static class Reviewformate
{
    public const string Word = "docx";
    public const string Pdf = "pdf";

    public static IReadOnlyList<string> Alle { get; } = [Word, Pdf];

    /// <summary>Alle Kombinationen Format × Zustand, z. B. <c>pdf:rel</c>.</summary>
    public static IReadOnlyList<string> Downloads { get; } =
        [.. Alle.SelectMany(f => new[] { "wip", "rel", "nr" }.Select(s => $"{f}:{s}"))];
}

/// <summary>Feld eines Review; <paramref name="Optionen"/> nur bei Auswahl.</summary>
public sealed record Reviewfeld(string Id, string Art, string Bezeichnung, string? Hinweis = null, IReadOnlyList<string>? Optionen = null);

/// <summary>
/// Einrichtung des After Action Review je Organisation (LO-13): Titel, Organisation, Logo, Abschnitte aus dem Einsatz,
/// frei definierbare Felder und erlaubte Dokumente je Zustand. Neue Felder erhalten eine nie wieder vergebene Kennung,
/// damit Werte entfernter Felder keinem neuen Feld zufallen.
/// </summary>
public sealed class Revieweinrichtung : Entity<Guid>, IMandantGebunden
{
    public const int FelderMax = 80;
    public const int OptionenMax = 30;
    public const int TitelMaxLaenge = 200;
    public const int BezeichnungMaxLaenge = 200;
    public const int HinweisMaxLaenge = 500;
    public const int OptionMaxLaenge = 100;
    public const int FeedbackFelderMax = 40;
    public const int EinleitungMaxLaenge = 1000;

    /// <summary>Logo als Data-URL, höchstens 1.5 MB Bild (Base64 rund 2 Mio. Zeichen).</summary>
    public const int LogoMaxLaenge = 2_100_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly List<string> _abschnitte = [];
    private readonly List<string> _downloads = [];

    private Revieweinrichtung()
        : base(Guid.CreateVersion7())
    {
        Titel = "After Action Review";
        Organisation = string.Empty;
        FelderJson = "[]";
        FeedbackAn = true;
        FeedbackEinleitung = string.Empty;
        FeedbackTage = 7;
        FeedbackTypenJson = "[]";
        FeedbackFelderJson = "[]";
    }

    public MandantId TenantId { get; private set; }

    public string Titel { get; private set; }

    public string Organisation { get; private set; }

    public string? Logo { get; private set; }

    public string FelderJson { get; private set; }

    /// <summary>Zuletzt vergebene Nummer einer Feldkennung (<c>f&lt;n&gt;</c>).</summary>
    public int Seq { get; private set; }

    public IReadOnlyList<string> Abschnitte => _abschnitte;

    public IReadOnlyList<string> Downloads => _downloads;

    public IReadOnlyList<Reviewfeld> Felder => JsonSerializer.Deserialize<List<Reviewfeld>>(FelderJson, Json) ?? [];

    /// <summary>Einsatzfeedback möglich (LO-18).</summary>
    public bool FeedbackAn { get; private set; }

    /// <summary>Text über den Fragen.</summary>
    public string FeedbackEinleitung { get; private set; }

    /// <summary>Frist in Tagen.</summary>
    public int FeedbackTage { get; private set; }

    /// <summary>Antworten in Review und Dokument ohne Namen («Rückmeldung n»).</summary>
    public bool FeedbackAnonym { get; private set; }

    public string FeedbackTypenJson { get; private set; }

    public string FeedbackFelderJson { get; private set; }

    /// <summary>Zuletzt vergebene Nummer einer Fragekennung (<c>q&lt;n&gt;</c>).</summary>
    public int FeedbackSeq { get; private set; }

    /// <summary>Einsatztypen, bei denen das Einsatzende das Feedback automatisch anfordert.</summary>
    public IReadOnlyList<Guid> FeedbackTypen => JsonSerializer.Deserialize<List<Guid>>(FeedbackTypenJson, Json) ?? [];

    public IReadOnlyList<Reviewfeld> FeedbackFelder => JsonSerializer.Deserialize<List<Reviewfeld>>(FeedbackFelderJson, Json) ?? [];

    /// <summary>Feedback lässt sich anfordern: eingeschaltet und mindestens eine Frage.</summary>
    public bool FeedbackMoeglich => FeedbackAn && FeedbackFelder.Any(f => Reviewfeldarten.HatWert(f.Art));

    /// <summary>Die klassischen Fragen des After Action Review.</summary>
    public static Revieweinrichtung Standard()
    {
        var e = new Revieweinrichtung();
        List<Reviewfeld> felder =
        [
            new("f1", Reviewfeldarten.Datum, "Datum des Reviews"),
            new("f2", Reviewfeldarten.Text, "Moderation"),
            new("f3", Reviewfeldarten.Text, "Teilnehmende am Review"),
            new("f4", Reviewfeldarten.Mehrzeilig, "Wetter und Wasserstand"),
            new("f5", Reviewfeldarten.Zwischentitel, "Ablauf"),
            new("f6", Reviewfeldarten.Mehrzeilig, "Was war geplant?"),
            new("f7", Reviewfeldarten.Mehrzeilig, "Was ist tatsächlich passiert?"),
            new("f8", Reviewfeldarten.Mehrzeilig, "Warum gab es Abweichungen?"),
            new("f9", Reviewfeldarten.Zwischentitel, "Erkenntnisse"),
            new("f10", Reviewfeldarten.Mehrzeilig, "Was lief gut?"),
            new("f11", Reviewfeldarten.Mehrzeilig, "Was können wir verbessern?"),
            new("f12", Reviewfeldarten.Mehrzeilig, "Massnahmen", "Wer macht was bis wann?"),
            new("f13", Reviewfeldarten.Bilder, "Bilder"),
        ];
        e.FelderJson = JsonSerializer.Serialize(felder, Json);
        e.Seq = felder.Count;
        List<Reviewfeld> fragen =
        [
            new("q1", Reviewfeldarten.Mehrzeilig, "Was lief aus deiner Sicht gut?"),
            new("q2", Reviewfeldarten.Mehrzeilig, "Was lief weniger gut?", "Probleme, Unklarheiten, Material"),
            new("q3", Reviewfeldarten.Mehrzeilig, "Was sollten wir beim nächsten Mal anders machen?"),
            new("q4", Reviewfeldarten.Auswahl, "Wie beurteilst du den Einsatz insgesamt?", null, ["sehr gut", "gut", "genügend", "ungenügend"]),
        ];
        e.FeedbackFelderJson = JsonSerializer.Serialize(fragen, Json);
        e.FeedbackSeq = fragen.Count;
        e.FeedbackEinleitung = "Deine Rückmeldung hilft, den Einsatz im After Action Review auszuwerten. Kurze Stichworte genügen.";
        e._abschnitte.AddRange(Reviewabschnitte.Standard);
        e._downloads.AddRange([$"{Reviewformate.Word}:rel", $"{Reviewformate.Pdf}:rel"]);
        return e;
    }

    public bool Erlaubt(string format, int? status) => _downloads.Contains($"{format}:{Reviewstatus.Kurz(status)}");

    public bool Zeigt(string abschnitt) => _abschnitte.Contains(abschnitt);

    /// <summary>
    /// Speichert die Einrichtung. Felder ohne Kennung sind neu; bestehende Kennungen müssen vorhanden sein.
    /// </summary>
    public Result Setzen(
        string titel,
        string? organisation,
        string? logo,
        IReadOnlyList<Reviewfeld> felder,
        IReadOnlyCollection<string> abschnitte,
        IReadOnlyCollection<string> downloads)
    {
        ArgumentNullException.ThrowIfNull(felder);
        titel = titel?.Trim() ?? string.Empty;
        organisation = organisation?.Trim() ?? string.Empty;
        if (titel.Length is 0 or > TitelMaxLaenge || organisation.Length > TitelMaxLaenge)
        {
            return Fehler.Validierung("review.titel_ungueltig", $"Titel mit 1 bis {TitelMaxLaenge} Zeichen, Organisation höchstens {TitelMaxLaenge}.");
        }

        if (!string.IsNullOrEmpty(logo) && (logo.Length > LogoMaxLaenge || Bildpruefung.AusDataUrl(logo) is null))
        {
            return Fehler.Validierung("review.logo_ungueltig", "Das Logo muss ein PNG oder JPEG bis 1.5 MB sein.");
        }

        if (felder.Count > FelderMax)
        {
            return Fehler.Validierung("review.zu_viele_felder", $"Höchstens {FelderMax} Felder.");
        }

        if (abschnitte.Any(a => !Reviewabschnitte.Alle.Contains(a)) || downloads.Any(d => !Reviewformate.Downloads.Contains(d)))
        {
            return Fehler.Validierung("review.einstellung_ungueltig", "Unbekannter Abschnitt oder unbekanntes Dokument.");
        }

        var geprueft = FelderPruefen(felder, Felder, Seq, "f", Reviewfeldarten.Alle);
        if (!geprueft.IstErfolg)
        {
            return geprueft.Fehler;
        }

        var (neu, seq) = geprueft.Wert;
        Titel = titel;
        Organisation = organisation;
        Logo = string.IsNullOrEmpty(logo) ? null : logo;
        FelderJson = JsonSerializer.Serialize(neu, Json);
        Seq = seq;
        _abschnitte.Clear();
        _abschnitte.AddRange(Reviewabschnitte.Alle.Where(abschnitte.Contains));
        _downloads.Clear();
        _downloads.AddRange(Reviewformate.Downloads.Where(downloads.Contains));
        return Result.Erfolg();
    }

    /// <summary>
    /// Feedback einrichten (LO-18): ein/aus, Einleitung, Frist in Tagen, Antworten ohne Namen, Einsatztypen mit
    /// automatischer Anforderung beim Einsatzende und Fragen (Kennungen <c>q&lt;n&gt;</c>, nie wieder vergeben).
    /// </summary>
    public Result FeedbackSetzen(bool an, string? einleitung, int tage, bool anonym, IReadOnlyCollection<Guid> typen, IReadOnlyList<Reviewfeld> felder)
    {
        ArgumentNullException.ThrowIfNull(typen);
        ArgumentNullException.ThrowIfNull(felder);
        einleitung = einleitung?.Trim() ?? string.Empty;
        if (einleitung.Length > EinleitungMaxLaenge)
        {
            return Fehler.Validierung("feedback.einleitung_ungueltig", $"Die Einleitung hat höchstens {EinleitungMaxLaenge} Zeichen.");
        }

        if (tage is < Feedbackanfrage.TageMin or > Feedbackanfrage.TageMax)
        {
            return Feedbackanfrage.FristUngueltig;
        }

        if (felder.Count > FeedbackFelderMax || typen.Count > 500)
        {
            return Fehler.Validierung("review.zu_viele_felder", $"Höchstens {FeedbackFelderMax} Fragen.");
        }

        var geprueft = FelderPruefen(felder, FeedbackFelder, FeedbackSeq, "q", Reviewfeldarten.Feedback);
        if (!geprueft.IstErfolg)
        {
            return geprueft.Fehler;
        }

        FeedbackAn = an;
        FeedbackEinleitung = einleitung;
        FeedbackTage = tage;
        FeedbackAnonym = anonym;
        FeedbackTypenJson = JsonSerializer.Serialize(typen.Distinct().ToList(), Json);
        FeedbackFelderJson = JsonSerializer.Serialize(geprueft.Wert.Felder, Json);
        FeedbackSeq = geprueft.Wert.Seq;
        return Result.Erfolg();
    }

    /// <summary>Prüft Felder; Felder ohne Kennung sind neu und erhalten <paramref name="praefix"/> mit der nächsten Nummer.</summary>
    private static Result<(List<Reviewfeld> Felder, int Seq)> FelderPruefen(
        IReadOnlyList<Reviewfeld> felder, IReadOnlyList<Reviewfeld> bisherige, int seq, string praefix, IReadOnlyList<string> arten)
    {
        var bisher = bisherige.Select(f => f.Id).ToHashSet();
        var neu = new List<Reviewfeld>();
        foreach (var f in felder)
        {
            var bezeichnung = f.Bezeichnung?.Trim() ?? string.Empty;
            var hinweis = string.IsNullOrWhiteSpace(f.Hinweis) ? null : f.Hinweis.Trim();
            if (!arten.Contains(f.Art) || bezeichnung.Length is 0 or > BezeichnungMaxLaenge || hinweis?.Length > HinweisMaxLaenge)
            {
                return Fehler.Validierung("review.feld_ungueltig", $"Jedes Feld braucht eine Art und eine Bezeichnung bis {BezeichnungMaxLaenge} Zeichen.");
            }

            IReadOnlyList<string>? optionen = null;
            if (f.Art == Reviewfeldarten.Auswahl)
            {
                var o = (f.Optionen ?? []).Select(x => x?.Trim() ?? string.Empty).Where(x => x.Length > 0).Distinct().ToList();
                if (o.Count is 0 or > OptionenMax || o.Any(x => x.Length > OptionMaxLaenge))
                {
                    return Fehler.Validierung("review.optionen_ungueltig", $"Eine Auswahl hat 1 bis {OptionenMax} Werte mit höchstens {OptionMaxLaenge} Zeichen.");
                }

                optionen = o;
            }

            string id;
            if (string.IsNullOrEmpty(f.Id))
            {
                id = $"{praefix}{++seq}";
            }
            else if (bisher.Contains(f.Id) && neu.All(n => n.Id != f.Id))
            {
                id = f.Id;
            }
            else
            {
                return Fehler.Validierung("review.feld_unbekannt", "Ein Feld ist unbekannt oder doppelt.");
            }

            neu.Add(new Reviewfeld(id, f.Art, bezeichnung, hinweis, optionen));
        }

        return (neu, seq);
    }
}

/// <summary>After Action Review eines beendeten Einsatzes (LO-13); Werte je Feldkennung.</summary>
public sealed class Review : Entity<Guid>, IMandantGebunden
{
    public const int TextMaxLaenge = 500;
    public const int MehrzeiligMaxLaenge = 20000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static readonly Fehler IstFreigegeben = Fehler.Konflikt("review.freigegeben", "Das Review ist freigegeben und abgeschlossen.");

    private Review(Guid einsatzId)
        : base(Guid.CreateVersion7())
    {
        EinsatzId = einsatzId;
        WerteJson = "{}";
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public string WerteJson { get; private set; }

    public int Status { get; private set; }

    public DateTimeOffset Geaendert { get; private set; }

    public Guid GeaendertVon { get; private set; }

    public DateTimeOffset? Freigegeben { get; private set; }

    public Guid? FreigegebenVon { get; private set; }

    public IReadOnlyDictionary<string, string> Werte => JsonSerializer.Deserialize<Dictionary<string, string>>(WerteJson, Json) ?? [];

    public static Review Neu(Guid einsatzId, Guid akteur, DateTimeOffset jetzt) =>
        new(einsatzId) { Geaendert = jetzt, GeaendertVon = akteur };

    /// <summary>
    /// Übernimmt die Werte der eingerichteten Felder; Werte entfernter Felder bleiben erhalten. Setzt das Review auf
    /// «in Arbeit».
    /// </summary>
    public Result Speichern(IReadOnlyDictionary<string, string?> werte, IReadOnlyList<Reviewfeld> felder, Guid akteur, DateTimeOffset jetzt)
    {
        ArgumentNullException.ThrowIfNull(werte);
        ArgumentNullException.ThrowIfNull(felder);
        if (Status == Reviewstatus.Freigegeben)
        {
            return IstFreigegeben;
        }

        var neu = new Dictionary<string, string>(Werte);
        foreach (var f in felder.Where(f => Reviewfeldarten.HatWert(f.Art)))
        {
            var wert = werte.GetValueOrDefault(f.Id)?.Trim();
            if (string.IsNullOrEmpty(wert))
            {
                neu.Remove(f.Id);
                continue;
            }

            if (!Reviewfeldarten.WertGueltig(f, wert))
            {
                return Fehler.Validierung("review.wert_ungueltig", $"Ungültiger Wert im Feld «{f.Bezeichnung}».");
            }

            neu[f.Id] = wert;
        }

        WerteJson = JsonSerializer.Serialize(neu, Json);
        Status = Reviewstatus.InArbeit;
        Beruehren(akteur, jetzt);
        return Result.Erfolg();
    }

    /// <summary>Vermerkt eine Änderung (auch an Bildern); «nicht relevant» wird wieder «in Arbeit».</summary>
    public void Beruehren(Guid akteur, DateTimeOffset jetzt)
    {
        if (Status == Reviewstatus.NichtRelevant)
        {
            Status = Reviewstatus.InArbeit;
        }

        Geaendert = jetzt;
        GeaendertVon = akteur;
    }

    public Result StatusSetzen(int status, Guid akteur, DateTimeOffset jetzt)
    {
        if (!Reviewstatus.Gueltig(status))
        {
            return Fehler.Validierung("review.status_ungueltig", "Unbekannter Zustand.");
        }

        Status = status;
        if (status == Reviewstatus.Freigegeben)
        {
            Freigegeben = jetzt;
            FreigegebenVon = akteur;
        }
        else
        {
            Freigegeben = null;
            FreigegebenVon = null;
            Geaendert = jetzt;
            GeaendertVon = akteur;
        }

        return Result.Erfolg();
    }
}

/// <summary>Bild eines Review (Feldart Bilder oder als Marke <c>[Bild &lt;id&gt;]</c> in einem mehrzeiligen Feld).</summary>
public sealed class Reviewbild : Entity<Guid>, IMandantGebunden
{
    public const int MaxJeReview = 50;
    public const int MaxBytes = 3 * 1024 * 1024;
    public const int BeschriftungMaxLaenge = 300;

    private Reviewbild(Guid einsatzId, string feldId, byte[] daten, string typ, int breite, int hoehe)
        : base(Guid.CreateVersion7())
    {
        EinsatzId = einsatzId;
        FeldId = feldId;
        Daten = daten;
        Typ = typ;
        Breite = breite;
        Hoehe = hoehe;
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public string FeldId { get; private set; }

    public string? Beschriftung { get; private set; }

    public byte[] Daten { get; private set; }

    /// <summary><c>png</c> oder <c>jpeg</c>.</summary>
    public string Typ { get; private set; }

    public int Breite { get; private set; }

    public int Hoehe { get; private set; }

    public string Inhaltstyp => "image/" + Typ;

    /// <summary>Marke im Text eines mehrzeiligen Feldes.</summary>
    public string Marke => $"[Bild {Id}]";

    public static Result<Reviewbild> Neu(Guid einsatzId, string feldId, byte[] daten, string? beschriftung)
    {
        if (daten is null || daten.Length is 0 or > MaxBytes || Bildpruefung.Lesen(daten) is not { } b)
        {
            return Fehler.Validierung("review.bild_ungueltig", "Bilder müssen PNG oder JPEG bis 3 MB sein.");
        }

        var bild = new Reviewbild(einsatzId, feldId, daten, b.Typ, b.Breite, b.Hoehe);
        var r = bild.Beschriften(beschriftung);
        return r.IstErfolg ? bild : r.Fehler;
    }

    public Result Beschriften(string? beschriftung)
    {
        beschriftung = string.IsNullOrWhiteSpace(beschriftung) ? null : beschriftung.Trim();
        if (beschriftung?.Length > BeschriftungMaxLaenge)
        {
            return Fehler.Validierung("review.beschriftung_ungueltig", $"Höchstens {BeschriftungMaxLaenge} Zeichen.");
        }

        Beschriftung = beschriftung;
        return Result.Erfolg();
    }
}

/// <summary>
/// Gesichertes PDF eines freigegebenen Review vor der ersten Stufe der Anonymisierung (LO-11); unveränderlich und nur
/// mit dem Recht «Gesicherte After Action Reviews abrufen» zugänglich.
/// </summary>
public sealed class Reviewsicherung : Entity<Guid>, IMandantGebunden, INichtExportiert
{
    private Reviewsicherung(Guid einsatzId, byte[] pdf, DateTimeOffset erstellt)
        : base(Guid.CreateVersion7())
    {
        EinsatzId = einsatzId;
        Pdf = pdf;
        Erstellt = erstellt;
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public byte[] Pdf { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public static Reviewsicherung Neu(Guid einsatzId, byte[] pdf, DateTimeOffset erstellt) => new(einsatzId, pdf, erstellt);
}
