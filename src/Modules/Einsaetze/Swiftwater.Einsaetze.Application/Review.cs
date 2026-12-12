using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Zustand des Review in Statistik und «Meine Einsätze».</summary>
public static class Reviewzustand
{
    public const string Keins = "keins";
    public const string InArbeit = "wip";
    public const string Freigegeben = "rel";
    public const string NichtRelevant = "nr";

    /// <summary>Gesichert vor der Anonymisierung (LO-11): nur noch als PDF mit eigenem Recht.</summary>
    public const string Gesichert = "gesichert";

    /// <summary>Anonymisiert und nicht freigegeben (LO-15): kein Review mehr möglich.</summary>
    public const string Gesperrt = "gesperrt";

    public static string Von(Einsatz e, Review? r, bool gesichert) =>
        gesichert ? Gesichert
        : e.FuerEinsatzkraefteAnonym && r?.Status != Reviewstatus.Freigegeben ? Gesperrt
        : r is null ? Keins
        : Reviewstatus.Kurz(r.Status);
}

/// <summary>Gemeinsames des After Action Review (LO-11, LO-13 bis LO-15).</summary>
internal static partial class Reviewhilfe
{
    public static readonly IReadOnlyList<string> Sprachen = ["de", "en", "fr", "it"];

    public static readonly Fehler Gesichert =
        Fehler.Konflikt("review.gesichert", "Das Review ist gesichert und nur noch als PDF verfügbar.");

    public static readonly Fehler Gesperrt =
        Fehler.Konflikt("review.gesperrt", "Der Einsatz ist anonymisiert; ein After Action Review ist nicht mehr möglich.");

    public static readonly Fehler EinsatzLaeuft =
        Fehler.Konflikt("review.einsatz_laeuft", "Ein After Action Review gibt es erst nach dem Ende des Einsatzes.");

    public static readonly Fehler KeinRecht =
        Fehler.Verboten("review.kein_recht", "Dafür fehlt das Recht.");

    public static readonly Fehler NichtErlaubt =
        Fehler.Verboten("review.dokument_nicht_erlaubt", "Dieses Dokument ist in der Organisation nicht freigeschaltet.");

    public static readonly Fehler NichtFreigegeben =
        Fehler.NichtGefunden("review.nicht_freigegeben", "Zu diesem Einsatz gibt es kein freigegebenes After Action Review.");

    public static readonly Fehler KeinBild = Fehler.NichtGefunden("review.bild_nicht_gefunden", "Dieses Bild gibt es nicht.");

    public static async Task<Revieweinrichtung> EinrichtungAsync(EinsatzDienst dienst, CancellationToken ct) =>
        await dienst.Speicher.RevieweinrichtungAsync(ct) ?? Revieweinrichtung.Standard();

    /// <summary>Einsatz und Review, sofern ein Review möglich ist: beendet, nicht gesichert, nicht gesperrt.</summary>
    public static async Task<Result<(Einsatz Einsatz, Review? Review)>> LadenAsync(EinsatzDienst dienst, Guid einsatzId, CancellationToken ct)
    {
        if (await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { } e)
        {
            return EinsatzDienst.NichtGefunden;
        }

        if (e.Laeuft)
        {
            return EinsatzLaeuft;
        }

        if ((await dienst.Speicher.ReviewGesichertAsync([einsatzId], ct)).Count > 0)
        {
            return Gesichert;
        }

        var r = await dienst.Speicher.ReviewAsync(einsatzId, ct);
        return e.FuerEinsatzkraefteAnonym && r?.Status != Reviewstatus.Freigegeben ? Gesperrt : (e, r);
    }

    /// <summary>Wie <see cref="LadenAsync"/>, zusätzlich nur, wenn nicht freigegeben (Bearbeiten).</summary>
    public static async Task<Result<(Einsatz Einsatz, Review? Review)>> BearbeitbarAsync(EinsatzDienst dienst, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await LadenAsync(dienst, einsatzId, ct);
        return geladen.IstErfolg && geladen.Wert.Review?.Status == Reviewstatus.Freigegeben ? Review.IstFreigegeben : geladen;
    }

    public static async Task<bool> HatAsync(EinsatzDienst dienst, Guid akteur, string recht, CancellationToken ct) =>
        (await dienst.RechteAsync(akteur, ct)).Hat(recht);

    public static string Sprache(string? sprache) => sprache is not null && Sprachen.Contains(sprache) ? sprache : "de";

    public static RevieweinrichtungDto AlsDto(Revieweinrichtung e) => new(
        e.Titel,
        e.Organisation,
        e.Logo,
        [.. e.Felder.Select(f => new ReviewfeldDto(f.Id, f.Art, f.Bezeichnung, f.Hinweis, f.Optionen))],
        e.Abschnitte,
        e.Downloads,
        new FeedbackeinrichtungDto(
            e.FeedbackAn,
            e.FeedbackEinleitung,
            e.FeedbackTage,
            e.FeedbackAnonym,
            e.FeedbackTypen,
            [.. e.FeedbackFelder.Select(f => new ReviewfeldDto(f.Id, f.Art, f.Bezeichnung, f.Hinweis, f.Optionen))]));

    /// <summary>Review mit Einsatzdaten; Namen anonym, wenn <paramref name="anonym"/> gesetzt ist.</summary>
    public static async Task<ReviewDto> DtoAsync(
        EinsatzDienst dienst,
        Einsatz e,
        Review? r,
        Revieweinrichtung einrichtung,
        Pseudonyme? anonym,
        bool darfBearbeiten,
        bool darfFreigeben,
        CancellationToken ct)
    {
        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([e.Id], ct);
        var namen = await dienst.NamenAsync(e.Id, teilnahmen, ct);
        var optionen = Auswertungshilfe.Optionen(await dienst.KonfigurationAsync(ct));
        string Name(Guid id) => anonym is not null && anonym.Konto(id) != id ? anonym.Person(id) : namen.GetValueOrDefault(id, "?");
        var ende = e.Beendet ?? dienst.Jetzt;

        var personen = teilnahmen
            .OrderBy(t => t.ErstAngenommen ?? t.Angenommen).ThenBy(t => t.Id)
            .Select(t => new ReviewpersonDto(Name(t.KontoId), optionen(t.EinrueckoptionId), t.ErstAngenommen ?? t.Angenommen, Math.Round(t.Einsatzzeit(ende).TotalSeconds)))
            .ToList();
        var rettlinge = (await dienst.Speicher.RettlingeAsync(e.Id, ct)).Where(x => !x.Entfernt).OrderBy(x => x.Nummer)
            .Select(x => new RevieweintragDto(
                anonym is null && !string.IsNullOrWhiteSpace(x.Name) ? x.Name : $"Rettling {x.Nummer}",
                anonym is null ? x.Beschreibung : null,
                x.Gerettet))
            .ToList();
        var nr = 0;
        var externe = (await dienst.Speicher.ExterneAsync(e.Id, ct)).OrderBy(x => x.Id)
            .Select(x => (x, Nummer: ++nr)).Where(x => !x.x.Entfernt)
            .Select(x => new RevieweintragDto(anonym is null ? x.x.Name : Anonymisierungskontext.ExterneBezeichnung(x.Nummer), anonym is null ? x.x.Beschreibung : null, null))
            .ToList();
        var bilder = (await dienst.Speicher.ReviewbilderAsync(e.Id, ct))
            .Select(b => new ReviewbildDto(b.Id, b.FeldId, b.Beschriftung, b.Breite, b.Hoehe)).ToList();
        var feedback = Feedbackhilfe.Antworten(await dienst.Speicher.FeedbackantwortenAsync(e.Id, ct), einrichtung.FeedbackAnonym, Name, anonym);
        var tabellen = new List<ReviewtabelleDto>();
        foreach (var quelle in dienst.Reviewquellen.OrderBy(q => Reviewabschnitte.Alle.ToList().IndexOf(q.Abschnitt)))
        {
            foreach (var t in await quelle.TabellenAsync(e.Id, ct))
            {
                tabellen.Add(t with
                {
                    Zeilen = [.. t.Zeilen.Select(z => (IReadOnlyList<ReviewzelleDto>)[.. z.Select(c => c switch
                    {
                        { Person: { } p } => new ReviewzelleDto(Text: Name(p)),
                        { Freitext: true, Text: { } x } when anonym is not null => c with { Text = anonym.Text(x) },
                        _ => c,
                    })])],
                });
            }
        }

        // ST-11: Statusverlauf aus dem Einsatzlog
        var status = (await dienst.Speicher.LogAsync(e.Id, ct)).Where(l => l.Art == "status").OrderBy(l => l.Zeit).ThenBy(l => l.Id)
            .Select(l => (l.Zeit, Daten: EinsatzDienst.Daten(l.Daten)))
            .Select(l => (IReadOnlyList<ReviewzelleDto>)
            [
                new(Zeit: l.Zeit),
                new(Text: l.Daten.GetValueOrDefault("person") is { } p && anonym is not null ? anonym.Text(p) : l.Daten.GetValueOrDefault("person")),
                new(Text: l.Daten.GetValueOrDefault("status")),
                new(Text: l.Daten.ContainsKey("auto") ? "review.st_automatisch" : "review.st_manuell", Schluessel: true),
            ])
            .ToList();
        if (status.Count > 0)
        {
            tabellen.Add(new ReviewtabelleDto(Reviewabschnitte.Statusverlauf, "review.abschnitt_st", ["review.zeit", "review.person", "review.st_status", "review.st_art"], status));
        }

        return new ReviewDto(
            e.Id,
            e.Typname,
            anonym?.Text(e.Meldung) ?? e.Meldung,
            e.Alarmzeit,
            ende,
            Statistik.IstUebung(e),
            AlsDto(einrichtung),
            r is not null,
            r?.Status ?? Reviewstatus.InArbeit,
            r?.Werte ?? new Dictionary<string, string>(),
            r?.Geaendert,
            r is null ? null : Name(r.GeaendertVon),
            r?.Freigegeben,
            r?.FreigegebenVon is { } f ? Name(f) : null,
            bilder,
            personen,
            rettlinge,
            externe,
            feedback,
            tabellen,
            darfBearbeiten && r?.Status != Reviewstatus.Freigegeben,
            darfFreigeben);
    }

    /// <summary>Einsatzlog für das Dokument; anonym wie die übrigen Namen.</summary>
    public static async Task<IReadOnlyList<EinsatzlogDto>> LogAsync(EinsatzDienst dienst, Guid einsatzId, Pseudonyme? anonym, CancellationToken ct)
    {
        var namen = await dienst.NamenAsync(einsatzId, await dienst.Speicher.TeilnahmenAsync([einsatzId], ct), ct);
        var log = await dienst.LogMitNachrichtenAsync(einsatzId, namen, "?", ct);
        return anonym is null ? log : [.. log.Select(anonym.Log)];
    }

    /// <summary>Erzeugt Word oder PDF.</summary>
    public static async Task<Result<Dokumentdatei>> DokumentAsync(
        EinsatzDienst dienst,
        IDokumentSchreiber schreiber,
        ITexte texte,
        ReviewDto review,
        bool mitLog,
        Pseudonyme? anonym,
        string format,
        string? sprache,
        CancellationToken ct)
    {
        if (!Reviewformate.Alle.Contains(format))
        {
            return Fehler.Validierung("review.format_ungueltig", "Unbekanntes Format.");
        }

        var bilder = await dienst.Speicher.ReviewbilderMitInhaltAsync(review.EinsatzId, ct);
        var log = mitLog ? await LogAsync(dienst, review.EinsatzId, anonym, ct) : null;
        var dokument = Reviewdokument.Bauen(review, bilder, log, texte, Sprache(sprache));
        var datum = TimeZoneInfo.ConvertTime(review.Alarmzeit, Zeitzone.Schweiz).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var name = $"AAR_{datum}_{Dateiname(review.Typname)}";
        return format == Reviewformate.Pdf
            ? new Dokumentdatei(schreiber.Pdf(dokument), "application/pdf", name + ".pdf")
            : new Dokumentdatei(schreiber.Docx(dokument), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", name + ".docx");
    }

    /// <summary>Entfernt die Marke eines Bildes aus allen Werten.</summary>
    public static string OhneMarke(string text, Guid bildId) =>
        text.Replace($"[Bild {bildId}]", string.Empty, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"[^\p{L}\p{N}_-]+")]
    private static partial Regex Unzulaessig();

    private static string Dateiname(string text)
    {
        var s = Unzulaessig().Replace(text.Normalize(NormalizationForm.FormC), "_").Trim('_');
        return s.Length == 0 ? "Einsatz" : s[..Math.Min(s.Length, 40)];
    }
}

// ---------- Einrichtung (LO-13) ----------

/// <summary>Einrichtung lesen; Recht «After Action Review einrichten».</summary>
public sealed record RevieweinrichtungAbfrage;

public sealed class RevieweinrichtungAbfrageHandler(EinsatzDienst dienst) : IHandler<RevieweinrichtungAbfrage, RevieweinrichtungDto>
{
    public async Task<Result<RevieweinrichtungDto>> Handle(RevieweinrichtungAbfrage anfrage, CancellationToken ct) =>
        Reviewhilfe.AlsDto(await Reviewhilfe.EinrichtungAsync(dienst, ct));
}

/// <summary>Einrichtung speichern; Recht «After Action Review einrichten».</summary>
public sealed record RevieweinrichtungSpeichernBefehl(Guid Akteur, RevieweinrichtungDto Daten);

public sealed class RevieweinrichtungSpeichernHandler(EinsatzDienst dienst) : IHandler<RevieweinrichtungSpeichernBefehl, RevieweinrichtungDto>
{
    public async Task<Result<RevieweinrichtungDto>> Handle(RevieweinrichtungSpeichernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var einrichtung = await dienst.Speicher.RevieweinrichtungAsync(ct);
        var neu = einrichtung is null;
        einrichtung ??= Revieweinrichtung.Standard();
        var ergebnis = einrichtung.Setzen(
            d.Titel,
            d.Organisation,
            d.Logo,
            Felder(d.Felder),
            d.Abschnitte ?? [],
            d.Downloads ?? []);
        if (ergebnis.IstErfolg && d.Feedback is { } fb)
        {
            ergebnis = einrichtung.FeedbackSetzen(fb.An, fb.Einleitung, fb.Tage, fb.Anonym, fb.Typen ?? [], Felder(fb.Felder));
        }

        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        if (neu)
        {
            dienst.Speicher.Hinzufuegen(einrichtung);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return Reviewhilfe.AlsDto(einrichtung);
    }

    private static List<Reviewfeld> Felder(IReadOnlyList<ReviewfeldDto>? felder) =>
        [.. (felder ?? []).Select(f => new Reviewfeld(f.Id ?? string.Empty, f.Art, f.Bezeichnung, f.Hinweis, f.Optionen))];
}

// ---------- Review in der Verwaltung (LO-13) ----------

/// <summary>Review eines beendeten Einsatzes; Recht «After Action Reviews erstellen», «freigeben» oder «Alle Einsätze auswerten».</summary>
public sealed record ReviewAbfrage(Guid Akteur, Guid EinsatzId);

public sealed class ReviewAbfrageHandler(EinsatzDienst dienst) : IHandler<ReviewAbfrage, ReviewDto>
{
    public async Task<Result<ReviewDto>> Handle(ReviewAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await Reviewhilfe.LadenAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var rechte = await dienst.RechteAsync(anfrage.Akteur, ct);
        var (e, r) = geladen.Wert;
        return await Reviewhilfe.DtoAsync(
            dienst, e, r, await Reviewhilfe.EinrichtungAsync(dienst, ct), null, rechte.Hat(Rechte.ReviewsErstellen), rechte.Hat(Rechte.ReviewsFreigeben), ct);
    }
}

/// <summary>Werte speichern; Recht «After Action Reviews erstellen», zum Freigeben zusätzlich «freigeben».</summary>
public sealed record ReviewSpeichernBefehl(Guid Akteur, Guid EinsatzId, ReviewSpeichernDto Daten);

public sealed class ReviewSpeichernHandler(EinsatzDienst dienst) : IHandler<ReviewSpeichernBefehl, ReviewDto>
{
    public async Task<Result<ReviewDto>> Handle(ReviewSpeichernBefehl anfrage, CancellationToken ct)
    {
        var rechte = await dienst.RechteAsync(anfrage.Akteur, ct);
        if (anfrage.Daten.Freigeben && !rechte.Hat(Rechte.ReviewsFreigeben))
        {
            return Reviewhilfe.KeinRecht;
        }

        var geladen = await Reviewhilfe.BearbeitbarAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var (e, r) = geladen.Wert;
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        var neu = r is null;
        r ??= Review.Neu(e.Id, anfrage.Akteur, dienst.Jetzt);
        var ergebnis = r.Speichern(anfrage.Daten.Werte ?? new Dictionary<string, string?>(), einrichtung.Felder, anfrage.Akteur, dienst.Jetzt);
        if (ergebnis.IstErfolg && anfrage.Daten.Freigeben)
        {
            ergebnis = r.StatusSetzen(Reviewstatus.Freigegeben, anfrage.Akteur, dienst.Jetzt);
        }

        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        if (neu)
        {
            dienst.Speicher.Hinzufuegen(r);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return await Reviewhilfe.DtoAsync(dienst, e, r, einrichtung, null, true, rechte.Hat(Rechte.ReviewsFreigeben), ct);
    }
}

/// <summary>
/// Zustand setzen: Freigeben und Zurücknehmen nur mit «After Action Reviews freigeben», «nicht relevant» mit «erstellen».
/// </summary>
public sealed record ReviewStatusBefehl(Guid Akteur, Guid EinsatzId, int Status);

public sealed class ReviewStatusHandler(EinsatzDienst dienst) : IHandler<ReviewStatusBefehl, ReviewDto>
{
    public async Task<Result<ReviewDto>> Handle(ReviewStatusBefehl anfrage, CancellationToken ct)
    {
        if (!Reviewstatus.Gueltig(anfrage.Status))
        {
            return Fehler.Validierung("review.status_ungueltig", "Unbekannter Zustand.");
        }

        var geladen = await Reviewhilfe.LadenAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var (e, r) = geladen.Wert;
        var rechte = await dienst.RechteAsync(anfrage.Akteur, ct);
        var freigabe = anfrage.Status == Reviewstatus.Freigegeben || r?.Status == Reviewstatus.Freigegeben;
        if (!rechte.Hat(freigabe ? Rechte.ReviewsFreigeben : Rechte.ReviewsErstellen))
        {
            return Reviewhilfe.KeinRecht;
        }

        var neu = r is null;
        r ??= Review.Neu(e.Id, anfrage.Akteur, dienst.Jetzt);
        var ergebnis = r.StatusSetzen(anfrage.Status, anfrage.Akteur, dienst.Jetzt);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        if (neu)
        {
            dienst.Speicher.Hinzufuegen(r);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return await Reviewhilfe.DtoAsync(
            dienst, e, r, await Reviewhilfe.EinrichtungAsync(dienst, ct), null, rechte.Hat(Rechte.ReviewsErstellen), rechte.Hat(Rechte.ReviewsFreigeben), ct);
    }
}

/// <summary>Bild hinzufügen; Recht «After Action Reviews erstellen», nicht bei freigegebenen.</summary>
public sealed record ReviewbildHinzufuegenBefehl(Guid Akteur, Guid EinsatzId, ReviewbildNeuDto Daten);

/// <summary>Beschriftung ändern.</summary>
public sealed record ReviewbildAendernBefehl(Guid Akteur, Guid EinsatzId, Guid BildId, string? Beschriftung);

/// <summary>Bild entfernen, samt seinen Marken im Text.</summary>
public sealed record ReviewbildEntfernenBefehl(Guid Akteur, Guid EinsatzId, Guid BildId);

public sealed class ReviewbildHandler(EinsatzDienst dienst)
    : IHandler<ReviewbildHinzufuegenBefehl, ReviewbildDto>,
      IHandler<ReviewbildAendernBefehl, ReviewbildDto>,
      IHandler<ReviewbildEntfernenBefehl, Erledigt>
{
    public async Task<Result<ReviewbildDto>> Handle(ReviewbildHinzufuegenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await BearbeitbarAsync(anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var (e, r) = geladen.Wert;
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        if (einrichtung.Felder.FirstOrDefault(f => f.Id == anfrage.Daten.FeldId) is not { Art: Reviewfeldarten.Bilder or Reviewfeldarten.Mehrzeilig })
        {
            return Fehler.Validierung("review.feld_unbekannt", "Bilder gehören in ein Bildfeld oder einen mehrzeiligen Text.");
        }

        if ((await dienst.Speicher.ReviewbilderAsync(e.Id, ct)).Count >= Reviewbild.MaxJeReview)
        {
            return Fehler.Validierung("review.zu_viele_bilder", $"Höchstens {Reviewbild.MaxJeReview} Bilder je Review.");
        }

        var daten = Bildpruefung.AusDataUrl(anfrage.Daten.Daten)?.Daten ?? [];
        var bild = Reviewbild.Neu(e.Id, anfrage.Daten.FeldId, daten, anfrage.Daten.Beschriftung);
        if (!bild.IstErfolg)
        {
            return bild.Fehler;
        }

        dienst.Speicher.Hinzufuegen(bild.Wert);
        Beruehren(e, r, anfrage.Akteur);
        await dienst.Speicher.SpeichernAsync(ct);
        return Dto(bild.Wert);
    }

    public async Task<Result<ReviewbildDto>> Handle(ReviewbildAendernBefehl anfrage, CancellationToken ct)
    {
        var geladen = await BearbeitbarAsync(anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        if (await dienst.Speicher.ReviewbildAsync(anfrage.EinsatzId, anfrage.BildId, ct) is not { } bild)
        {
            return Reviewhilfe.KeinBild;
        }

        var ergebnis = bild.Beschriften(anfrage.Beschriftung);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        Beruehren(geladen.Wert.Einsatz, geladen.Wert.Review, anfrage.Akteur);
        await dienst.Speicher.SpeichernAsync(ct);
        return Dto(bild);
    }

    public async Task<Result<Erledigt>> Handle(ReviewbildEntfernenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await BearbeitbarAsync(anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        if (await dienst.Speicher.ReviewbildAsync(anfrage.EinsatzId, anfrage.BildId, ct) is not { } bild)
        {
            return Reviewhilfe.KeinBild;
        }

        dienst.Speicher.Entfernen(bild);
        var (e, r) = geladen.Wert;
        if (r is not null)
        {
            var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
            var werte = r.Werte.ToDictionary(w => w.Key, w => (string?)Reviewhilfe.OhneMarke(w.Value, bild.Id));
            r.Speichern(werte, einrichtung.Felder.Where(f => f.Art == Reviewfeldarten.Mehrzeilig && werte.ContainsKey(f.Id)).ToList(), anfrage.Akteur, dienst.Jetzt);
        }

        Beruehren(e, r, anfrage.Akteur);
        await dienst.Speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    private static ReviewbildDto Dto(Reviewbild b) => new(b.Id, b.FeldId, b.Beschriftung, b.Breite, b.Hoehe);

    private async Task<Result<(Einsatz Einsatz, Review? Review)>> BearbeitbarAsync(Guid einsatzId, CancellationToken ct) =>
        await Reviewhilfe.BearbeitbarAsync(dienst, einsatzId, ct);

    /// <summary>Ein Bild ändert das Review: Es entsteht, falls nötig, und gilt als in Arbeit.</summary>
    private void Beruehren(Einsatz e, Review? r, Guid akteur)
    {
        if (r is null)
        {
            dienst.Speicher.Hinzufuegen(Review.Neu(e.Id, akteur, dienst.Jetzt));
        }
        else
        {
            r.Beruehren(akteur, dienst.Jetzt);
        }
    }
}

/// <summary>Bild abrufen; Zugriff wie das Review selbst.</summary>
public sealed record ReviewbildAbfrage(Guid Akteur, Guid EinsatzId, Guid BildId);

public sealed class ReviewbildAbfrageHandler(EinsatzDienst dienst) : IHandler<ReviewbildAbfrage, Dokumentdatei>
{
    public async Task<Result<Dokumentdatei>> Handle(ReviewbildAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await Reviewhilfe.LadenAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        return await dienst.Speicher.ReviewbildAsync(anfrage.EinsatzId, anfrage.BildId, ct) is { } b
            ? new Dokumentdatei(b.Daten, b.Inhaltstyp, $"{b.Id}.{b.Typ}")
            : Reviewhilfe.KeinBild;
    }
}

/// <summary>Word oder PDF; Namen auf Wunsch anonym (LO-13). Nur Dokumente, die die Einrichtung für den Zustand erlaubt.</summary>
public sealed record ReviewDokumentAbfrage(Guid Akteur, Guid EinsatzId, string Format, bool Anonym, string? Sprache);

public sealed class ReviewDokumentAbfrageHandler(EinsatzDienst dienst, IDokumentSchreiber schreiber, ITexte texte) : IHandler<ReviewDokumentAbfrage, Dokumentdatei>
{
    public async Task<Result<Dokumentdatei>> Handle(ReviewDokumentAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await Reviewhilfe.LadenAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var (e, r) = geladen.Wert;
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        if (!einrichtung.Erlaubt(anfrage.Format, r?.Status))
        {
            return Reviewhilfe.NichtErlaubt;
        }

        var anonym = anfrage.Anonym ? await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct) : null;
        var dto = await Reviewhilfe.DtoAsync(dienst, e, r, einrichtung, anonym, false, false, ct);
        return await Reviewhilfe.DokumentAsync(dienst, schreiber, texte, dto, einrichtung.Zeigt(Reviewabschnitte.Log), anonym, anfrage.Format, anfrage.Sprache, ct);
    }
}

/// <summary>Gesichertes PDF (LO-11); Recht «Gesicherte After Action Reviews abrufen».</summary>
public sealed record ReviewsicherungAbfrage(Guid EinsatzId);

public sealed class ReviewsicherungAbfrageHandler(EinsatzDienst dienst) : IHandler<ReviewsicherungAbfrage, Dokumentdatei>
{
    public async Task<Result<Dokumentdatei>> Handle(ReviewsicherungAbfrage anfrage, CancellationToken ct) =>
        await Reviewsiegel.DateiAsync(dienst, anfrage.EinsatzId, ct);
}

// ---------- Meine Einsätze (LO-12 bis LO-14) ----------

/// <summary>Freigegebenes Review eines eigenen Einsatzes; Knopf «After Action Review ansehen».</summary>
public sealed record MeinReviewAbfrage(Guid Akteur, Guid EinsatzId);

public sealed class MeinReviewAbfrageHandler(EinsatzDienst dienst) : IHandler<MeinReviewAbfrage, ReviewDto>
{
    public async Task<Result<ReviewDto>> Handle(MeinReviewAbfrage anfrage, CancellationToken ct)
    {
        var zugriff = await MeinReviewZugriff.PruefenAsync(dienst, anfrage.Akteur, anfrage.EinsatzId, Einsichtsknopf.Review, ct);
        if (!zugriff.IstErfolg)
        {
            return zugriff.Fehler;
        }

        var (e, r, anonym) = zugriff.Wert;
        return await Reviewhilfe.DtoAsync(dienst, e, r, await Reviewhilfe.EinrichtungAsync(dienst, ct), anonym, false, false, ct);
    }
}

/// <summary>Bild eines freigegebenen eigenen Review.</summary>
public sealed record MeinReviewbildAbfrage(Guid Akteur, Guid EinsatzId, Guid BildId);

public sealed class MeinReviewbildAbfrageHandler(EinsatzDienst dienst) : IHandler<MeinReviewbildAbfrage, Dokumentdatei>
{
    public async Task<Result<Dokumentdatei>> Handle(MeinReviewbildAbfrage anfrage, CancellationToken ct)
    {
        var zugriff = await MeinReviewZugriff.PruefenAsync(dienst, anfrage.Akteur, anfrage.EinsatzId, Einsichtsknopf.Review, ct);
        if (!zugriff.IstErfolg)
        {
            return zugriff.Fehler;
        }

        return await dienst.Speicher.ReviewbildAsync(anfrage.EinsatzId, anfrage.BildId, ct) is { } b
            ? new Dokumentdatei(b.Daten, b.Inhaltstyp, $"{b.Id}.{b.Typ}")
            : Reviewhilfe.KeinBild;
    }
}

/// <summary>Word oder PDF eines freigegebenen eigenen Review, ohne Rückfrage (LO-13); Namen gemäss Einsicht.</summary>
public sealed record MeinReviewDokumentAbfrage(Guid Akteur, Guid EinsatzId, string Format, string? Sprache);

public sealed class MeinReviewDokumentAbfrageHandler(EinsatzDienst dienst, IDokumentSchreiber schreiber, ITexte texte) : IHandler<MeinReviewDokumentAbfrage, Dokumentdatei>
{
    public async Task<Result<Dokumentdatei>> Handle(MeinReviewDokumentAbfrage anfrage, CancellationToken ct)
    {
        var knopf = anfrage.Format == Reviewformate.Pdf ? Einsichtsknopf.ReviewPdf : Einsichtsknopf.ReviewWord;
        var zugriff = await MeinReviewZugriff.PruefenAsync(dienst, anfrage.Akteur, anfrage.EinsatzId, knopf, ct);
        if (!zugriff.IstErfolg)
        {
            return zugriff.Fehler;
        }

        var (e, r, anonym) = zugriff.Wert;
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        var dto = await Reviewhilfe.DtoAsync(dienst, e, r, einrichtung, anonym, false, false, ct);
        // LO-04: Ohne den Knopf «Log» entfällt das Einsatzlog auch im Review
        var einsicht = await Auswertungshilfe.EinsichtAsync(dienst, ct);
        var mitLog = einrichtung.Zeigt(Reviewabschnitte.Log) && einsicht.Zeigt(Einsichtsknopf.Log);
        return await Reviewhilfe.DokumentAsync(dienst, schreiber, texte, dto, mitLog, anonym, anfrage.Format, anfrage.Sprache, ct);
    }
}

/// <summary>Gesichertes PDF eines eigenen Einsatzes (LO-14); Recht «Gesicherte After Action Reviews abrufen», unabhängig von den Knöpfen.</summary>
public sealed record MeineReviewsicherungAbfrage(Guid Akteur, Guid EinsatzId);

public sealed class MeineReviewsicherungAbfrageHandler(EinsatzDienst dienst) : IHandler<MeineReviewsicherungAbfrage, Dokumentdatei>
{
    public async Task<Result<Dokumentdatei>> Handle(MeineReviewsicherungAbfrage anfrage, CancellationToken ct)
    {
        if (!await Reviewhilfe.HatAsync(dienst, anfrage.Akteur, Rechte.ReviewsGesichertAbrufen, ct))
        {
            return Reviewhilfe.KeinRecht;
        }

        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([anfrage.EinsatzId], ct);
        return teilnahmen.Any(t => t.KontoId == anfrage.Akteur)
            ? await Reviewsiegel.DateiAsync(dienst, anfrage.EinsatzId, ct)
            : EinsatzDienst.NichtGefunden;
    }
}

/// <summary>Zugriff auf ein eigenes Review: Knopf eingeschaltet, Teilnahme, freigegeben, nicht gesichert (LO-11, LO-12).</summary>
internal static class MeinReviewZugriff
{
    public static async Task<Result<(Einsatz Einsatz, Review Review, Pseudonyme? Anonym)>> PruefenAsync(
        EinsatzDienst dienst, Guid akteur, Guid einsatzId, string knopf, CancellationToken ct)
    {
        var zugriff = await MeinZugriff.PruefenAsync(dienst, akteur, einsatzId, knopf, ct);
        if (!zugriff.IstErfolg)
        {
            return zugriff.Fehler;
        }

        var geladen = await Reviewhilfe.LadenAsync(dienst, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        return geladen.Wert.Review is { Status: Reviewstatus.Freigegeben } r
            ? (zugriff.Wert.Einsatz, r, zugriff.Wert.Anonym)
            : Reviewhilfe.NichtFreigegeben;
    }
}

// ---------- Sicherung vor der Anonymisierung (LO-11) ----------

/// <summary>
/// Sichert ein freigegebenes Review vor der ersten Stufe der Anonymisierung als vollständiges PDF (alle Abschnitte mit Log,
/// Namen). Pro Einsatz gibt es eine Sicherung; sie bleibt unverändert.
/// </summary>
public sealed class Reviewsiegel(EinsatzDienst dienst, IDokumentSchreiber schreiber, ITexte texte)
{
    public static readonly Fehler Fehlgeschlagen =
        Fehler.Konflikt("anonymisierung.review_sicherung", "Das After Action Review liess sich nicht sichern; es wurde nicht anonymisiert.");

    public static readonly Fehler Keine =
        Fehler.NichtGefunden("review.keine_sicherung", "Zu diesem Einsatz gibt es kein gesichertes After Action Review.");

    public static async Task<Result<Dokumentdatei>> DateiAsync(EinsatzDienst dienst, Guid einsatzId, CancellationToken ct)
    {
        if (await dienst.Speicher.ReviewsicherungAsync(einsatzId, ct) is not { } s)
        {
            return Keine;
        }

        var e = await dienst.Speicher.EinsatzAsync(einsatzId, ct);
        var datum = TimeZoneInfo.ConvertTime(e?.Alarmzeit ?? s.Erstellt, Zeitzone.Schweiz).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new Dokumentdatei(s.Pdf, "application/pdf", $"AAR_{datum}.pdf");
    }

    /// <summary>Sichert, falls freigegeben und noch nicht gesichert; speichert nicht selbst.</summary>
    public async Task<Result> SichernAsync(Einsatz e, CancellationToken ct)
    {
        if (await dienst.Speicher.ReviewAsync(e.Id, ct) is not { Status: Reviewstatus.Freigegeben } r
            || (await dienst.Speicher.ReviewGesichertAsync([e.Id], ct)).Count > 0)
        {
            return Result.Erfolg();
        }

        try
        {
            var dto = await Reviewhilfe.DtoAsync(dienst, e, r, await Reviewhilfe.EinrichtungAsync(dienst, ct), null, false, false, ct);
            var log = await Reviewhilfe.LogAsync(dienst, e.Id, null, ct);
            var bilder = await dienst.Speicher.ReviewbilderMitInhaltAsync(e.Id, ct);
            var pdf = schreiber.Pdf(Reviewdokument.Bauen(dto, bilder, log, texte, "de", alleAbschnitte: true));
            dienst.Speicher.Hinzufuegen(Reviewsicherung.Neu(e.Id, pdf, dienst.Jetzt));
            return Result.Erfolg();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            return Fehlgeschlagen;
        }
    }
}
