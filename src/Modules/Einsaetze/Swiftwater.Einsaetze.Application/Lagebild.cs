using System.Globalization;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Lagebild als PDF (LO-21); nur die Einsatzleitung, Funktion «sitrep».</summary>
public sealed record LagebildPdfBefehl(Guid Akteur, Guid EinsatzId, LagebildPdfAnfrage Daten);

/// <summary>
/// Lagebild für die Übergabe an Partner (LO-21): Kopf, Skizze der Lage ohne Kartenkacheln (PLS, Suchgebiet,
/// Einsatzkräfte, Externe, Markierungen, Rettlinge, Massstab, Nordpfeil, Legende), PLS in LV95 und WGS84,
/// Fliessgeschwindigkeit und Drift, Rettlinge, Einsatzkräfte je Spezialrolle, Aufträge, Markierungen und die letzten
/// 20 Einträge des Einsatzlogs. Das Erstellen steht im Einsatzlog.
/// </summary>
public sealed class LagebildPdfHandler(EinsatzDienst dienst, ILagestand lage, IDokumentSchreiber schreiber, ITexte texte) :
    IHandler<LagebildPdfBefehl, Dokumentdatei>
{
    public const string Funktion = "sitrep";
    public const int LogEintraege = 20;
    public const int SuchgebietPunkteMax = 50_000;

    private const string FarbePls = "#d32f2f";
    private const string FarbeSuchgebiet = "#1e88e5";
    private const string FarbeKraft = "#2e7d32";
    private const string FarbeRettling = "#ef6c00";

    public static readonly Fehler Ungueltig = Fehler.Validierung("lagebild.ungueltig", "Ausschnitt oder Suchgebiet ist ungültig.");

    public async Task<Result<Dokumentdatei>> Handle(LagebildPdfBefehl befehl, CancellationToken ct)
    {
        var d = befehl.Daten;
        if (!Gueltig(d))
        {
            return Ungueltig;
        }

        var geladen = await dienst.LadenAsync(befehl.Akteur, befehl.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var k = geladen.Wert;
        if (EinsatzDienst.FunktionPruefen(k, Funktion) is { IstErfolg: false } aus)
        {
            return aus.Fehler!;
        }

        if (!k.Leitung)
        {
            return EinsatzDienst.KeineLeitung;
        }

        var sprache = d.Sprache is "de" or "en" or "fr" or "it" ? d.Sprache : "de";
        var e = k.Einsatz;
        var jetzt = dienst.Jetzt;
        var stand = await lage.StandAsync(e.Id, ct);
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        var namen = await dienst.NamenAsync(e.Id, k.Teilnahmen, ct);
        var rettlinge = (await dienst.Speicher.RettlingeAsync(e.Id, ct)).Where(r => !r.Entfernt).OrderBy(r => r.Nummer).ToList();
        var externe = (await dienst.Speicher.ExterneAsync(e.Id, ct)).Where(x => !x.Entfernt).ToList();
        var pseudonyme = d.Anonym ? await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct) : null;
        var log = await Reviewhilfe.LogAsync(dienst, e.Id, pseudonyme, ct);

        string T(string s, IReadOnlyDictionary<string, string>? w = null) => texte.Text(sprache, s, w);
        string Rolle(Guid? id) => k.Konfig.Spezialrollen.FirstOrDefault(r => r.Id == id)?.Name ?? string.Empty;
        string Option(Guid id) => k.Konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == id)?.Name ?? string.Empty;
        string Kraft(Domain.Teilnahme t) => d.Anonym
            ? (t.SpezialrolleId is { } r ? Rolle(r) : Option(t.EinrueckoptionId))
            : namen.GetValueOrDefault(t.KontoId, "?");
        string RettlingName(Domain.Rettling r) => d.Anonym || string.IsNullOrWhiteSpace(r.Name)
            ? T("lagebild.rettling_n", new Dictionary<string, string> { ["nummer"] = Zahl(r.Nummer) })
            : $"#{Zahl(r.Nummer)} {r.Name}";

        var kraefte = k.Aktive.Where(t => t.Breite is not null && k.Konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == t.EinrueckoptionId)?.StandortTeilen != false).ToList();
        var bloecke = new List<Dokumentblock>();

        // Skizze
        var elemente = new List<(Skizzenart Art, IReadOnlyList<double[]> Punkte, string Farbe, string? Text, double Staerke)>();
        foreach (var linie in d.Suchgebiet ?? [])
        {
            elemente.Add((Skizzenart.Linie, linie, FarbeSuchgebiet, null, 2.5));
        }

        foreach (var m in stand.Markierungen)
        {
            var art = m.Form switch { Lageform.Linie => Skizzenart.Linie, Lageform.Bereich => Skizzenart.Bereich, _ => Skizzenart.Punkt };
            elemente.Add((art, m.Punkte, m.Farbe, art == Skizzenart.Punkt ? m.Name : null, art == Skizzenart.Punkt ? 5 : 1.2));
        }

        foreach (var x in externe.Where(x => x.Breite is not null))
        {
            elemente.Add((Skizzenart.Punkt, [[x.Breite!.Value, x.Laenge!.Value]], x.Farbe, x.Kuerzel ?? x.Name, 5));
        }

        foreach (var t in kraefte)
        {
            elemente.Add((Skizzenart.Punkt, [[t.Breite!.Value, t.Laenge!.Value]], FarbeKraft, Kraft(t), 5));
        }

        foreach (var r in rettlinge)
        {
            if (stand.RettlingPls.FirstOrDefault(p => p.RettlingId == r.Id) is { } p)
            {
                elemente.Add((Skizzenart.Punkt, [[p.Breite, p.Laenge]], FarbeRettling, RettlingName(r) + " " + T("lagebild.pls"), 6));
            }

            if (r.Breite is { } rb && r.Laenge is { } rl)
            {
                elemente.Add((Skizzenart.Punkt, [[rb, rl]], FarbeRettling, RettlingName(r), 7));
            }
        }

        if (stand.Pls is { } pls)
        {
            elemente.Add((Skizzenart.Punkt, [[pls.Breite, pls.Laenge]], FarbePls, T("lagebild.pls"), 8));
        }

        if (Skizzieren(d.Ausschnitt, elemente, T) is { } skizze)
        {
            bloecke.Add(new Ueberschrift(T("lagebild.karte")));
            bloecke.Add(skizze);
        }

        // Lage
        bloecke.Add(new Ueberschrift(T("lagebild.lage")));
        var lagezeilen = new List<IReadOnlyList<string>>();
        if (stand.Pls is { } p0)
        {
            var (ost, nord) = Lv95(p0.Breite, p0.Laenge);
            var plsZeit = p0.Alarmzeit ? e.Alarmzeit : p0.Zeit;
            lagezeilen.Add([T("lagebild.pls_lv95"), $"{ost.ToString("N0", Ch)} / {nord.ToString("N0", Ch)}"]);
            lagezeilen.Add([T("lagebild.pls_wgs84"), $"{p0.Breite.ToString("0.00000", CultureInfo.InvariantCulture)}, {p0.Laenge.ToString("0.00000", CultureInfo.InvariantCulture)}"]);
            lagezeilen.Add([T("lagebild.pls_zeit"), Zeit(plsZeit)]);
            if (stand.Fliessgeschwindigkeit is { } v && v > 0)
            {
                lagezeilen.Add([T("lagebild.fliess"), $"{v.ToString("0.0", CultureInfo.InvariantCulture)} m/s ({(v * 3.6).ToString("0.0", CultureInfo.InvariantCulture)} km/h)"]);
                var km = Math.Max(0, (jetzt - plsZeit).TotalSeconds) * v / 1000;
                lagezeilen.Add([T("lagebild.drift"), $"{km.ToString("0.0", CultureInfo.InvariantCulture)} km"]);
            }
        }
        else
        {
            lagezeilen.Add([T("lagebild.pls_wgs84"), T("lagebild.kein_pls")]);
        }

        bloecke.Add(new Tabelle(null, lagezeilen));

        // Rettlinge
        if (k.FunktionAn(EinsatzDienst.FunktionRettlinge))
        {
            bloecke.Add(new Ueberschrift(T("lagebild.rettlinge"), 2));
            bloecke.Add(rettlinge.Count == 0
                ? new Absatz(T("lagebild.keine"))
                : new Tabelle(
                    [T("lagebild.rettling"), T("lagebild.status")],
                    [.. rettlinge.Select(r => (IReadOnlyList<string>)[RettlingName(r), T("lagebild.stand_" + r.Stand.ToLowerInvariant())])]));
        }

        // Einsatzkräfte je Spezialrolle
        bloecke.Add(new Ueberschrift(T("lagebild.kraefte"), 2));
        var gruppen = k.Aktive
            .GroupBy(t => t.SpezialrolleId is { } r ? Rolle(r) : T("lagebild.ohne_rolle"))
            .OrderBy(g => g.Key, StringComparer.CurrentCulture)
            .Select(g => (IReadOnlyList<string>)(d.Anonym
                ? [g.Key, Zahl(g.Count())]
                : [g.Key, Zahl(g.Count()), string.Join(", ", g.Select(t => namen.GetValueOrDefault(t.KontoId, "?")).Order(StringComparer.CurrentCulture))]))
            .ToList();
        bloecke.Add(gruppen.Count == 0
            ? new Absatz(T("lagebild.keine"))
            : new Tabelle(d.Anonym ? [T("lagebild.rolle"), T("lagebild.anzahl")] : [T("lagebild.rolle"), T("lagebild.anzahl"), T("lagebild.personen")], gruppen));

        if (externe.Count > 0)
        {
            bloecke.Add(new Ueberschrift(T("lagebild.externe"), 2));
            bloecke.Add(new Tabelle(
                [T("lagebild.name"), T("lagebild.rolle")],
                [.. externe.Select(x => (IReadOnlyList<string>)[x.Name, Rolle(x.SpezialrolleId)])]));
        }

        // Aufträge und Markierungen
        var auftraege = stand.Markierungen.Where(m => m.AuftragRolleId is not null).ToList();
        if (auftraege.Count > 0)
        {
            bloecke.Add(new Ueberschrift(T("lagebild.auftraege"), 2));
            bloecke.Add(new Tabelle(
                [T("lagebild.auftrag"), T("lagebild.rolle")],
                [.. auftraege.Select(m => (IReadOnlyList<string>)[m.Name, Rolle(m.AuftragRolleId)])]));
        }

        var markierungen = stand.Markierungen.Where(m => m.AuftragRolleId is null).ToList();
        if (markierungen.Count > 0)
        {
            bloecke.Add(new Ueberschrift(T("lagebild.markierungen"), 2));
            bloecke.Add(new Tabelle(
                [T("lagebild.name"), T("lagebild.form")],
                [.. markierungen.Select(m => (IReadOnlyList<string>)[pseudonyme?.Text(m.Name) ?? m.Name, T("lagebild.form_" + m.Form.ToString().ToLowerInvariant())])]));
        }

        // Letzte Einträge des Einsatzlogs
        bloecke.Add(new Ueberschrift(T("lagebild.log"), 2));
        var letzte = log.TakeLast(LogEintraege).Reverse().ToList();
        bloecke.Add(letzte.Count == 0
            ? new Absatz(T("lagebild.keine"))
            : new Tabelle(
                [T("review.zeit"), T("review.person"), T("review.eintrag")],
                [.. letzte.Select(l => (IReadOnlyList<string>)[Zeit(l.Zeit), l.Person ?? string.Empty, T("einsatzlog." + l.Art, l.Daten)])]));

        if (d.Anonym)
        {
            bloecke.Add(new Absatz(T("lagebild.hinweis_anonym"), Klein: true));
        }

        List<string> untertitel = [];
        if (!string.IsNullOrWhiteSpace(einrichtung.Organisation))
        {
            untertitel.Add(einrichtung.Organisation);
        }

        var meldung = pseudonyme?.Text(e.Meldung) ?? e.Meldung;
        untertitel.Add($"{e.Typname} · {meldung}");
        untertitel.Add(T("lagebild.zeiten", new Dictionary<string, string> { ["alarm"] = Zeit(e.Alarmzeit), ["stand"] = Zeit(jetzt) }));

        var titel = T("lagebild.titel");
        var dokument = new Dokument(titel, untertitel, Bildpruefung.AusDataUrl(einrichtung.Logo), bloecke, $"{titel} · {e.Typname} · {Zeit(jetzt)}");
        var datei = new Dokumentdatei(schreiber.Pdf(dokument), "application/pdf", $"lagebild-{TimeZoneInfo.ConvertTime(jetzt, Zeitzone.Schweiz):yyyyMMdd-HHmm}.pdf");

        dienst.Loggen(e.Id, befehl.Akteur, d.Anonym ? "lagebild_anonym" : "lagebild");
        await dienst.Speicher.SpeichernAsync(ct);
        return datei;
    }

    private static readonly int[] Stufen = [1, 2, 5, 10];

    private static readonly CultureInfo Ch = CultureInfo.GetCultureInfo("de-CH");

    private static string Zahl(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static string Zeit(DateTimeOffset t) => TimeZoneInfo.ConvertTime(t, Zeitzone.Schweiz).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    public static bool Gueltig(LagebildPdfAnfrage d)
    {
        static bool Punkt(double[] p) => p is { Length: 2 } && p[0] is >= -90 and <= 90 && p[1] is >= -180 and <= 180;
        if (d.Ausschnitt is { } a && (a.Length != 4 || !Punkt([a[0], a[1]]) || !Punkt([a[2], a[3]]) || a[0] >= a[2] || a[1] >= a[3]))
        {
            return false;
        }

        var linien = d.Suchgebiet ?? [];
        return linien.Sum(l => l?.Count ?? 0) <= SuchgebietPunkteMax && linien.All(l => l is not null && l.All(p => p is not null && Punkt(p)));
    }

    /// <summary>WGS84 nach LV95 (Näherung von swisstopo, rund 1 m).</summary>
    public static (double Ost, double Nord) Lv95(double breite, double laenge)
    {
        var phi = ((breite * 3600) - 169028.66) / 10000;
        var lam = ((laenge * 3600) - 26782.5) / 10000;
        var ost = 2600072.37 + (211455.93 * lam) - (10938.51 * lam * phi) - (0.36 * lam * phi * phi) - (44.54 * lam * lam * lam);
        var nord = 1200147.07 + (308807.95 * phi) + (3745.25 * lam * lam) + (76.63 * phi * phi) - (194.56 * lam * lam * phi) + (119.79 * phi * phi * phi);
        return (ost, nord);
    }

    /// <summary>
    /// Projiziert die Elemente in den Ausschnitt (sonst alle Punkte mit 10 % Rand) mit gleichem Massstab in beiden
    /// Richtungen; null, wenn es nichts zu zeichnen gibt.
    /// </summary>
    public static Skizze? Skizzieren(
        double[]? ausschnitt,
        IReadOnlyList<(Skizzenart Art, IReadOnlyList<double[]> Punkte, string Farbe, string? Text, double Staerke)> elemente,
        Func<string, IReadOnlyDictionary<string, string>?, string> t)
    {
        double sued, west, nord, ost;
        if (ausschnitt is { Length: 4 })
        {
            (sued, west, nord, ost) = (ausschnitt[0], ausschnitt[1], ausschnitt[2], ausschnitt[3]);
        }
        else
        {
            var alle = elemente.SelectMany(e => e.Punkte).ToList();
            if (alle.Count == 0)
            {
                return null;
            }

            (sued, nord) = (alle.Min(p => p[0]), alle.Max(p => p[0]));
            (west, ost) = (alle.Min(p => p[1]), alle.Max(p => p[1]));

            // Mindestens rund 500 m, dazu 10 % Rand
            var minGrad = 0.0045;
            if (nord - sued < minGrad)
            {
                var m = (nord + sued) / 2;
                (sued, nord) = (m - (minGrad / 2), m + (minGrad / 2));
            }

            if (ost - west < minGrad)
            {
                var m = (ost + west) / 2;
                (west, ost) = (m - (minGrad / 2), m + (minGrad / 2));
            }

            var rb = (nord - sued) * 0.1;
            var rl = (ost - west) * 0.1;
            (sued, nord, west, ost) = (sued - rb, nord + rb, west - rl, ost + rl);
        }

        var cos = Math.Cos((sued + nord) / 2 * Math.PI / 180);
        var breiteM = (ost - west) * cos * 111_320;
        var hoeheM = (nord - sued) * 111_320;
        if (breiteM <= 0 || hoeheM <= 0)
        {
            return null;
        }

        double[] P(double[] p) => [(p[1] - west) / (ost - west), (nord - p[0]) / (nord - sued)];
        static bool Innen(double[] q) => q[0] is >= -0.05 and <= 1.05 && q[1] is >= -0.05 and <= 1.05;

        var gezeichnet = new List<Skizzenelement>();
        foreach (var (art, punkte, farbe, text, staerke) in elemente)
        {
            var q = punkte.Select(P).ToList();
            if (q.Count == 0 || (art == Skizzenart.Punkt ? !Innen(q[0]) : !q.Any(Innen)))
            {
                continue;
            }

            gezeichnet.Add(new Skizzenelement(art, q, Farbe(farbe), text, staerke));
        }

        // Massstab: runde Länge um ein Viertel der Breite
        var ziel = breiteM / 4;
        var stufe = Math.Pow(10, Math.Floor(Math.Log10(ziel)));
        var laenge = Stufen.Select(f => f * stufe).Last(l => l <= ziel);
        var massstab = laenge >= 1000 ? $"{(laenge / 1000).ToString("0.#", CultureInfo.InvariantCulture)} km" : $"{laenge.ToString("0", CultureInfo.InvariantCulture)} m";

        List<(string, string)> legende =
        [
            (FarbePls, t("lagebild.pls", null)),
            (FarbeSuchgebiet, t("lagebild.suchgebiet", null)),
            (FarbeKraft, t("lagebild.kraefte", null)),
            (FarbeRettling, t("lagebild.rettlinge", null)),
            ("#6c757d", t("lagebild.externe_markierungen", null)),
        ];
        return new Skizze(hoeheM / breiteM, gezeichnet, massstab, laenge / breiteM, legende, t("lagebild.nur_pdf", null));
    }

    private static string Farbe(string f) => f.Length == 7 && f[0] == '#' && f.Skip(1).All(Uri.IsHexDigit) ? f.ToLowerInvariant() : "#6c757d";
}
