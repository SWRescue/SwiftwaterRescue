using System.Globalization;
using System.Text.RegularExpressions;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Inhalt des After Action Review als Dokument (LO-13): Titel, Organisation und Logo, Statuszeile, Einsatzdaten, Felder
/// (kurze als Tabelle, mehrzeilige als Frage mit Antwort samt Bildern, Zwischentitel als Abschnitt), Listen und
/// optional das Einsatzlog. Die Texte kommen aus den Wörterbüchern der Oberfläche.
/// </summary>
internal static partial class Reviewdokument
{
    public static Dokument Bauen(ReviewDto r, IReadOnlyList<Reviewbild> bilder, IReadOnlyList<EinsatzlogDto>? log, ITexte texte, string sprache, bool alleAbschnitte = false)
    {
        string T(string schluessel, IReadOnlyDictionary<string, string>? werte = null) => texte.Text(sprache, schluessel, werte);
        var e = r.Einrichtung;
        bool Zeigt(string abschnitt) => alleAbschnitte || e.Abschnitte.Contains(abschnitt);
        var bloecke = new List<Dokumentblock>();

        if (Zeigt(Reviewabschnitte.Einsatz))
        {
            bloecke.Add(new Ueberschrift(T("review.einsatzdaten")));
            bloecke.Add(new Tabelle(null,
            [
                [T("review.typ"), r.Typname],
                [T("review.meldung"), r.Meldung],
                [T("review.alarm"), Zeit(r.Alarmzeit)],
                [T("review.ende"), Zeit(r.Beendet)],
                [T("review.dauer"), Dauer((r.Beendet - r.Alarmzeit).TotalSeconds)],
                [T("review.art"), T(r.Uebung ? "review.uebung" : "review.einsatz")],
            ]));
        }

        var zeilen = new List<IReadOnlyList<string>>();
        void Leeren()
        {
            if (zeilen.Count > 0)
            {
                bloecke.Add(new Tabelle(null, [.. zeilen]));
                zeilen.Clear();
            }
        }

        var bildIds = bilder.ToDictionary(b => b.Id);
        var verwendet = new HashSet<Guid>();
        Bild BildBlock(Reviewbild b) => new(b.Daten, b.Typ, b.Breite, b.Hoehe, b.Beschriftung);

        if (e.Felder.Count > 0)
        {
            bloecke.Add(new Ueberschrift(T("review.angaben")));
        }

        foreach (var f in e.Felder)
        {
            var wert = r.Werte.GetValueOrDefault(f.Id ?? string.Empty);
            switch (f.Art)
            {
                case Reviewfeldarten.Zwischentitel:
                    Leeren();
                    bloecke.Add(new Ueberschrift(f.Bezeichnung));
                    break;
                case Reviewfeldarten.Mehrzeilig:
                    Leeren();
                    bloecke.Add(new Ueberschrift(f.Bezeichnung, 2));
                    if (string.IsNullOrWhiteSpace(wert))
                    {
                        bloecke.Add(new Absatz("–"));
                    }
                    else
                    {
                        // Marken [Bild <id>] teilen den Text in Absätze und Bilder; eine Marke ohne Bild bleibt Text
                        var start = 0;
                        foreach (Match m in Marke().Matches(wert))
                        {
                            if (!Guid.TryParse(m.Groups[1].Value, out var id) || !bildIds.TryGetValue(id, out var b) || !verwendet.Add(id))
                            {
                                continue;
                            }

                            Text(bloecke, wert[start..m.Index]);
                            bloecke.Add(BildBlock(b));
                            start = m.Index + m.Length;
                        }

                        Text(bloecke, wert[start..]);
                    }

                    foreach (var b in bilder.Where(b => b.FeldId == f.Id && !verwendet.Contains(b.Id)))
                    {
                        verwendet.Add(b.Id);
                        bloecke.Add(BildBlock(b));
                    }

                    break;
                case Reviewfeldarten.Bilder:
                    Leeren();
                    var eigene = bilder.Where(b => b.FeldId == f.Id && verwendet.Add(b.Id)).ToList();
                    bloecke.Add(new Ueberschrift(f.Bezeichnung, 2));
                    if (eigene.Count == 0)
                    {
                        bloecke.Add(new Absatz("–"));
                    }

                    bloecke.AddRange(eigene.Select(BildBlock));
                    break;
                default:
                    zeilen.Add([f.Bezeichnung, Wert(f.Art, wert, T)]);
                    break;
            }
        }

        Leeren();

        if (Zeigt(Reviewabschnitte.Einsatzkraefte))
        {
            bloecke.Add(new Ueberschrift(T("review.einsatzkraefte")));
            bloecke.Add(r.Einsatzkraefte.Count == 0
                ? new Absatz(T("review.keine"))
                : new Tabelle(
                    [T("review.name"), T("review.einrueckoption"), T("review.eintritt"), T("review.einsatzzeit")],
                    [.. r.Einsatzkraefte.Select(p => (IReadOnlyList<string>)[p.Name, p.Einrueckoption, Zeit(p.Angenommen), Dauer(p.Sekunden)])]));
        }

        if (Zeigt(Reviewabschnitte.Rettlinge))
        {
            bloecke.Add(new Ueberschrift(T("review.rettlinge")));
            bloecke.Add(r.Rettlinge.Count == 0
                ? new Absatz(T("review.keine"))
                : new Tabelle(
                    [T("review.name"), T("review.beschreibung"), T("review.gerettet")],
                    [.. r.Rettlinge.Select(x => (IReadOnlyList<string>)[x.Name, x.Beschreibung ?? string.Empty, x.Zeit is { } z ? Zeit(z) : "–"])]));
        }

        if (Zeigt(Reviewabschnitte.Externe))
        {
            bloecke.Add(new Ueberschrift(T("review.externe")));
            bloecke.Add(r.Externe.Count == 0
                ? new Absatz(T("review.keine"))
                : new Tabelle(
                    [T("review.name"), T("review.beschreibung")],
                    [.. r.Externe.Select(x => (IReadOnlyList<string>)[x.Name, x.Beschreibung ?? string.Empty])]));
        }

        // LO-13: Wasserzeiten, Checklisten und Mängel aus den anderen Modulen
        foreach (var abschnitt in new[] { Reviewabschnitte.Wasserzeiten, Reviewabschnitte.Statusverlauf, Reviewabschnitte.Checklisten }.Where(Zeigt))
        {
            bloecke.Add(new Ueberschrift(T("review.abschnitt_" + abschnitt)));
            var tabellen = r.Tabellen.Where(t => t.Abschnitt == abschnitt).ToList();
            if (tabellen.Count == 0)
            {
                bloecke.Add(new Absatz(T("review.keine")));
            }

            foreach (var t in tabellen)
            {
                if (t.Titel != "review.abschnitt_" + abschnitt)
                {
                    bloecke.Add(new Ueberschrift(T(t.Titel), 2));
                }

                bloecke.Add(new Tabelle(
                    [.. t.Spalten.Select(x => T(x))],
                    [.. t.Zeilen.Select(z => (IReadOnlyList<string>)[.. z.Select(c => Zelle(c, x => T(x)))])]));
            }
        }

        // LO-18: Antworten des Einsatzfeedbacks, je Antwort die beantworteten Fragen
        if (Zeigt(Reviewabschnitte.Feedback) && e.Feedback is { } fb)
        {
            bloecke.Add(new Ueberschrift(T("review.feedback")));
            if (r.Feedback.Count == 0)
            {
                bloecke.Add(new Absatz(T("review.keine")));
            }

            foreach (var a in r.Feedback)
            {
                bloecke.Add(new Ueberschrift(
                    a.Name ?? T("review.rueckmeldung", new Dictionary<string, string> { ["n"] = a.Nummer.ToString(CultureInfo.InvariantCulture) }), 2));
                var antworten = fb.Felder
                    .Where(f => Reviewfeldarten.HatWert(f.Art) && a.Werte.ContainsKey(f.Id ?? string.Empty))
                    .Select(f => (IReadOnlyList<string>)[f.Bezeichnung, Wert(f.Art, a.Werte[f.Id!], T)])
                    .ToList();
                bloecke.Add(antworten.Count == 0 ? new Absatz("–") : new Tabelle([T("review.frage"), T("review.antwort")], antworten));
            }
        }

        if (log is not null)
        {
            bloecke.Add(new Ueberschrift(T("review.log")));
            bloecke.Add(log.Count == 0
                ? new Absatz(T("review.keine"))
                : new Tabelle(
                    [T("review.zeit"), T("review.person"), T("review.eintrag")],
                    [.. log.Select(l => (IReadOnlyList<string>)[Zeit(l.Zeit), l.Person ?? string.Empty, T("einsatzlog." + l.Art, l.Daten)])]));
        }

        List<string> untertitel = [];
        if (!string.IsNullOrWhiteSpace(e.Organisation))
        {
            untertitel.Add(e.Organisation);
        }

        untertitel.Add($"{r.Typname} · {Zeit(r.Alarmzeit)}");
        untertitel.Add(Statuszeile(r, T));

        return new Dokument(
            e.Titel,
            untertitel,
            Bildpruefung.AusDataUrl(e.Logo),
            bloecke,
            $"{e.Titel} · {r.Typname} · {Zeit(r.Alarmzeit)}");
    }

    public static string Statuszeile(ReviewDto r, Func<string, IReadOnlyDictionary<string, string>?, string> t) =>
        !r.Vorhanden ? t("review.status_text_keins", null)
        : r.Status == Reviewstatus.Freigegeben && r.Freigegeben is { } am
            ? t("review.status_text_rel", new Dictionary<string, string> { ["datum"] = Zeit(am), ["person"] = r.FreigegebenVon ?? "?" })
        : r.Status == Reviewstatus.NichtRelevant ? t("review.status_text_nr", null)
        : t("review.status_text_wip", null);

    [GeneratedRegex(@"\[Bild ([0-9a-fA-F-]{36})\]")]
    private static partial Regex Marke();

    private static void Text(List<Dokumentblock> bloecke, string text)
    {
        text = text.Trim('\n', '\r', ' ');
        if (text.Length > 0)
        {
            bloecke.Add(new Absatz(text));
        }
    }

    private static string Wert(string art, string? wert, Func<string, IReadOnlyDictionary<string, string>?, string> t)
    {
        if (string.IsNullOrWhiteSpace(wert))
        {
            return art == Reviewfeldarten.JaNein ? t("review.nein", null) : "–";
        }

        return art switch
        {
            Reviewfeldarten.JaNein => t("review.ja", null),
            Reviewfeldarten.Datum when DateOnly.TryParseExact(wert, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) =>
                d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            _ => wert,
        };
    }

    /// <summary>Text einer Zelle; Zeiten in Schweizer Zeit, Dauern als Stunden:Minuten.</summary>
    public static string Zelle(ReviewzelleDto c, Func<string, string> t) => c switch
    {
        { Zeit: { } z } => Zeit(z),
        { Sekunden: { } s } => Dauer(s),
        { Schluessel: true, Text: { } x } => t(x),
        _ => c.Text ?? string.Empty,
    };

    private static string Zeit(DateTimeOffset zeit) =>
        TimeZoneInfo.ConvertTime(zeit, Zeitzone.Schweiz).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    private static string Dauer(double sekunden)
    {
        var s = (long)Math.Max(0, sekunden);
        return string.Create(CultureInfo.InvariantCulture, $"{s / 3600}:{s / 60 % 60:00}");
    }
}
