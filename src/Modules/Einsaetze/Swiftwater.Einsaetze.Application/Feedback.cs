using System.Globalization;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Gemeinsames des Einsatzfeedbacks (LO-17 bis LO-20).</summary>
internal static class Feedbackhilfe
{
    public static readonly Fehler Aus =
        Fehler.Konflikt("feedback.aus", "Das Einsatzfeedback ist ausgeschaltet oder hat keine Fragen.");

    public static readonly Fehler Niemand =
        Fehler.Konflikt("feedback.niemand", "Es gibt keine Einsatzkräfte, die gefragt werden könnten.");

    public static readonly Fehler NichtOffen =
        Fehler.Konflikt("feedback.nicht_offen", "Diese Feedback-Anfrage ist nicht mehr offen.");

    public static readonly Fehler KeineAnfrage =
        Fehler.NichtGefunden("feedback.keine_anfrage", "Für diesen Einsatz wurde kein Feedback angefordert.");

    public static IReadOnlyList<ReviewfeldDto> Felder(Revieweinrichtung e) =>
        [.. e.FeedbackFelder.Select(f => new ReviewfeldDto(f.Id, f.Art, f.Bezeichnung, f.Hinweis, f.Optionen))];

    /// <summary>Antworten mit Laufnummer; ohne Namen gemäss Einrichtung oder nach dem Lösen vom Konto, Texte wie die übrigen anonym.</summary>
    public static IReadOnlyList<FeedbackantwortDto> Antworten(
        IReadOnlyList<Feedbackantwort> antworten, bool ohneNamen, Func<Guid, string> name, Pseudonyme? anonym) =>
        [.. antworten.Select((a, i) => new FeedbackantwortDto(
            a.Id,
            ohneNamen || a.KontoId is not { } k ? null : name(k),
            i + 1,
            a.Geaendert,
            anonym is null ? a.Werte : a.Werte.ToDictionary(w => w.Key, w => anonym.Text(w.Value))))];

    /// <summary>Teilnehmende, die gefragt werden.</summary>
    public static async Task<IReadOnlyList<Guid>> PersonenAsync(EinsatzDienst dienst, Guid einsatzId, CancellationToken ct) =>
        [.. (await dienst.Speicher.TeilnahmenAsync([einsatzId], ct)).Select(t => t.KontoId).Distinct()];

    /// <summary>
    /// Fordert an oder erinnert: Gefragt sind die bisher Gefragten und die Teilnehmenden; benachrichtigt werden alle ohne
    /// Antwort ausser der anfordernden Person. Speichert und liefert die Anzahl Benachrichtigter.
    /// </summary>
    public static async Task<Result<int>> AnfordernAsync(
        EinsatzDienst dienst, Einsatz e, int tage, string? mitteilung, Guid? von, CancellationToken ct)
    {
        var personen = await PersonenAsync(dienst, e.Id, ct);
        if (personen.Count == 0)
        {
            return Niemand;
        }

        var anfrage = await dienst.Speicher.FeedbackanfrageAsync(e.Id, ct);
        if (anfrage is null)
        {
            var neu = Feedbackanfrage.Neu(e.Id, personen, tage, mitteilung, von, dienst.Jetzt);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            anfrage = neu.Wert;
            dienst.Speicher.Hinzufuegen(anfrage);
        }
        else
        {
            var r = anfrage.Erinnern(personen, tage, mitteilung, dienst.Jetzt);
            if (!r.IstErfolg)
            {
                return r.Fehler;
            }
        }

        var beantwortet = (await dienst.Speicher.FeedbackantwortenAsync(e.Id, ct)).Select(a => a.KontoId).OfType<Guid>().ToHashSet();
        var an = anfrage.Gefragte.Where(g => !beantwortet.Contains(g) && g != von).ToList();
        await dienst.Speicher.SpeichernAsync(ct);
        if (an.Count > 0)
        {
            var bis = TimeZoneInfo.ConvertTime(anfrage.Bis, Zeitzone.Schweiz).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
            var meldung = e.Meldung.Length > 80 ? e.Meldung[..80] + "…" : e.Meldung;
            await dienst.Meldungen.SendenAsync(
                an,
                new MeldungDto("feedback", string.Empty, e.Id, "Normal", $"Feedback: {e.Typname}", $"Bitte gib bis {bis} eine Rückmeldung zu «{meldung}».", e.Typfarbe, null),
                push: true,
                ct);
        }

        return an.Count;
    }

    /// <summary>LO-18: Beim Einsatzende automatisch anfordern, wenn für den Einsatztyp eingestellt.</summary>
    public static async Task AutomatischAsync(EinsatzDienst dienst, Einsatz e, CancellationToken ct)
    {
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        if (einrichtung.FeedbackMoeglich
            && einrichtung.FeedbackTypen.Contains(e.EinsatztypId)
            && await dienst.Speicher.FeedbackanfrageAsync(e.Id, ct) is null)
        {
            await AnfordernAsync(dienst, e, einrichtung.FeedbackTage, null, null, ct);
        }
    }

    /// <summary>Stand für den AAR-Arbeitsplatz; Namen anonym mit <paramref name="anonym"/>.</summary>
    public static async Task<FeedbackDto> DtoAsync(
        EinsatzDienst dienst, Einsatz e, Revieweinrichtung einrichtung, bool anonym, bool darfAnfordern, CancellationToken ct)
    {
        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([e.Id], ct);
        var namen = await dienst.NamenAsync(e.Id, teilnahmen, ct);
        var pseudonyme = anonym ? await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct) : null;
        string Name(Guid id) => pseudonyme?.Person(id) ?? namen.GetValueOrDefault(id, "?");

        var antworten = await dienst.Speicher.FeedbackantwortenAsync(e.Id, ct);
        FeedbackanfrageDto? stand = null;
        if (await dienst.Speicher.FeedbackanfrageAsync(e.Id, ct) is { } a)
        {
            var beantwortet = antworten.Select(x => x.KontoId).OfType<Guid>().ToHashSet();
            var ausstehend = a.Gefragte.Where(g => !beantwortet.Contains(g)).ToList();
            stand = new FeedbackanfrageDto(
                a.Erstellt,
                a.ErstelltVon is { } v ? Name(v) : null,
                a.Bis,
                pseudonyme is null || a.Mitteilung is null ? a.Mitteilung : pseudonyme.Text(a.Mitteilung),
                a.Geschlossen,
                a.Erinnert,
                a.Offen(dienst.Jetzt),
                a.Gefragte.Count,
                a.Gefragte.Count - ausstehend.Count,
                einrichtung.FeedbackAnonym || pseudonyme is not null ? [] : [.. ausstehend.Select(Name).Order(StringComparer.CurrentCulture)]);
        }

        return new FeedbackDto(
            einrichtung.FeedbackAn,
            einrichtung.FeedbackTage,
            einrichtung.FeedbackAnonym,
            Felder(einrichtung),
            stand,
            Antworten(antworten, einrichtung.FeedbackAnonym, Name, pseudonyme),
            teilnahmen.Select(t => t.KontoId).Distinct().Count(),
            darfAnfordern && einrichtung.FeedbackMoeglich);
    }

    /// <summary>
    /// Offene Anfragen an eine Person (LO-17): Feedback eingeschaltet, Anfrage offen, Einsatz beendet und nicht
    /// anonymisiert, Review weder freigegeben noch gesichert.
    /// </summary>
    public static async Task<IReadOnlyList<(Einsatz Einsatz, Feedbackanfrage Anfrage)>> OffeneAsync(
        EinsatzDienst dienst, Revieweinrichtung einrichtung, Guid akteur, CancellationToken ct)
    {
        if (!einrichtung.FeedbackAn)
        {
            return [];
        }

        var anfragen = (await dienst.Speicher.OffeneFeedbackanfragenAsync(dienst.Jetzt, ct)).Where(a => a.Gefragte.Contains(akteur)).ToList();
        if (anfragen.Count == 0)
        {
            return [];
        }

        var ids = anfragen.Select(a => a.EinsatzId).ToList();
        var gesichert = await dienst.Speicher.ReviewGesichertAsync(ids, ct);
        var freigegeben = (await dienst.Speicher.ReviewsAsync(ids, ct)).Where(r => r.Status == Reviewstatus.Freigegeben).Select(r => r.EinsatzId).ToHashSet();
        var ergebnis = new List<(Einsatz, Feedbackanfrage)>();
        foreach (var a in anfragen)
        {
            if (!gesichert.Contains(a.EinsatzId) && !freigegeben.Contains(a.EinsatzId)
                && await dienst.Speicher.EinsatzAsync(a.EinsatzId, ct) is { Laeuft: false, FuerEinsatzkraefteAnonym: false } e)
            {
                ergebnis.Add((e, a));
            }
        }

        return [.. ergebnis.OrderByDescending(x => x.Item1.Alarmzeit)];
    }

    public static async Task<MeinFeedbackDto> MeinDtoAsync(
        EinsatzDienst dienst, Einsatz e, Feedbackanfrage a, Feedbackantwort? antwort, Guid akteur, bool anonym, CancellationToken ct)
    {
        var meldung = anonym ? (await Pseudonyme.FuerAsync(dienst, akteur, e.Id, ct)).Text(e.Meldung) : e.Meldung;
        return new MeinFeedbackDto(
            e.Id, e.Typname, e.Typfarbe, meldung, e.Alarmzeit, a.Bis, a.Mitteilung, antwort?.Geaendert, antwort?.Werte ?? new Dictionary<string, string>());
    }
}

/// <summary>Einsatzfeedback eines Einsatzes (LO-19); Zugriff wie das Review, Namen auf Wunsch anonym.</summary>
public sealed record FeedbackAbfrage(Guid Akteur, Guid EinsatzId, bool Anonym);

public sealed class FeedbackAbfrageHandler(EinsatzDienst dienst) : IHandler<FeedbackAbfrage, FeedbackDto>
{
    public async Task<Result<FeedbackDto>> Handle(FeedbackAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await Reviewhilfe.LadenAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var (e, r) = geladen.Wert;
        var darf = await Reviewhilfe.HatAsync(dienst, anfrage.Akteur, Rechte.ReviewsErstellen, ct) && r?.Status != Reviewstatus.Freigegeben;
        return await Feedbackhilfe.DtoAsync(
            dienst, e, await Reviewhilfe.EinrichtungAsync(dienst, ct), anfrage.Anonym || e.IstAnonymisiert(Anonymisierungsstufen.Anzeige), darf, ct);
    }
}

/// <summary>Feedback anfordern oder erinnern (LO-17); Recht «After Action Reviews erstellen», Review bearbeitbar.</summary>
public sealed record FeedbackAnfordernBefehl(Guid Akteur, Guid EinsatzId, FeedbackAnfordernDto Daten);

/// <summary>Feedback abschliessen: keine weiteren Antworten (erneut anfordern öffnet wieder).</summary>
public sealed record FeedbackSchliessenBefehl(Guid Akteur, Guid EinsatzId);

public sealed class FeedbackAnfordernHandler(EinsatzDienst dienst)
    : IHandler<FeedbackAnfordernBefehl, FeedbackAngefordertDto>,
      IHandler<FeedbackSchliessenBefehl, FeedbackDto>
{
    public async Task<Result<FeedbackAngefordertDto>> Handle(FeedbackAnfordernBefehl anfrage, CancellationToken ct)
    {
        var geladen = await Reviewhilfe.BearbeitbarAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        if (!einrichtung.FeedbackMoeglich)
        {
            return Feedbackhilfe.Aus;
        }

        var e = geladen.Wert.Einsatz;
        var n = await Feedbackhilfe.AnfordernAsync(dienst, e, anfrage.Daten.Tage ?? einrichtung.FeedbackTage, anfrage.Daten.Mitteilung, anfrage.Akteur, ct);
        if (!n.IstErfolg)
        {
            return n.Fehler;
        }

        return new FeedbackAngefordertDto(n.Wert, await Feedbackhilfe.DtoAsync(dienst, e, einrichtung, e.IstAnonymisiert(Anonymisierungsstufen.Anzeige), true, ct));
    }

    public async Task<Result<FeedbackDto>> Handle(FeedbackSchliessenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await Reviewhilfe.LadenAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        if (await dienst.Speicher.FeedbackanfrageAsync(anfrage.EinsatzId, ct) is not { } a)
        {
            return Feedbackhilfe.KeineAnfrage;
        }

        a.Schliessen(dienst.Jetzt);
        await dienst.Speicher.SpeichernAsync(ct);
        var (e, r) = geladen.Wert;
        return await Feedbackhilfe.DtoAsync(
            dienst, e, await Reviewhilfe.EinrichtungAsync(dienst, ct), e.IstAnonymisiert(Anonymisierungsstufen.Anzeige), r?.Status != Reviewstatus.Freigegeben, ct);
    }
}

/// <summary>Offene Anfragen an die angemeldete Person, auch ohne Einsicht in eigene Einsätze (LO-17).</summary>
public sealed record MeineFeedbacksAbfrage(Guid Akteur);

/// <summary>Eigene Antwort speichern, änderbar bis zur Frist (LO-17).</summary>
public sealed record MeinFeedbackSpeichernBefehl(Guid Akteur, Guid EinsatzId, MeinFeedbackSpeichernDto Daten);

public sealed class MeinFeedbackHandler(EinsatzDienst dienst)
    : IHandler<MeineFeedbacksAbfrage, MeineFeedbacksDto>,
      IHandler<MeinFeedbackSpeichernBefehl, MeinFeedbackDto>
{
    public async Task<Result<MeineFeedbacksDto>> Handle(MeineFeedbacksAbfrage anfrage, CancellationToken ct)
    {
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        var offen = await Feedbackhilfe.OffeneAsync(dienst, einrichtung, anfrage.Akteur, ct);
        var antworten = offen.Count == 0
            ? []
            : await dienst.Speicher.FeedbackantwortenVonAsync(anfrage.Akteur, [.. offen.Select(o => o.Einsatz.Id)], ct);
        var anonym = await AnonymAsync(ct);
        var liste = new List<MeinFeedbackDto>();
        foreach (var (e, a) in offen)
        {
            liste.Add(await Feedbackhilfe.MeinDtoAsync(dienst, e, a, antworten.FirstOrDefault(x => x.EinsatzId == e.Id), anfrage.Akteur, anonym, ct));
        }

        return new MeineFeedbacksDto(einrichtung.FeedbackEinleitung, einrichtung.FeedbackAnonym, Feedbackhilfe.Felder(einrichtung), liste);
    }

    public async Task<Result<MeinFeedbackDto>> Handle(MeinFeedbackSpeichernBefehl anfrage, CancellationToken ct)
    {
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        var offen = (await Feedbackhilfe.OffeneAsync(dienst, einrichtung, anfrage.Akteur, ct)).FirstOrDefault(o => o.Einsatz.Id == anfrage.EinsatzId);
        if (offen.Einsatz is null)
        {
            return Feedbackhilfe.NichtOffen;
        }

        var werte = anfrage.Daten.Werte ?? new Dictionary<string, string?>();
        var bisher = await dienst.Speicher.FeedbackantwortenVonAsync(anfrage.Akteur, [anfrage.EinsatzId], ct);
        var antwort = bisher.Count > 0 ? bisher[0] : null;
        if (antwort is null)
        {
            var neu = Feedbackantwort.Neu(anfrage.EinsatzId, anfrage.Akteur, werte, einrichtung.FeedbackFelder, dienst.Jetzt);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            antwort = neu.Wert;
            dienst.Speicher.Hinzufuegen(antwort);
        }
        else
        {
            var r = antwort.Setzen(werte, einrichtung.FeedbackFelder, dienst.Jetzt);
            if (!r.IstErfolg)
            {
                return r.Fehler;
            }
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return await Feedbackhilfe.MeinDtoAsync(dienst, offen.Einsatz, offen.Anfrage, antwort, anfrage.Akteur, await AnonymAsync(ct), ct);
    }

    /// <summary>Meldung wie unter «Meine Einsätze»: anonym, ausser die Einsicht ist vollständig.</summary>
    private async Task<bool> AnonymAsync(CancellationToken ct) =>
        (await Auswertungshilfe.EinsichtAsync(dienst, ct)).Art != Einsichtsart.Vollstaendig;
}

/// <summary>Einsatzlog im AAR-Arbeitsplatz (LO-19); Zugriff wie das Review, anonym ab der Stufe «Anzeige».</summary>
public sealed record ReviewlogAbfrage(Guid EinsatzId);

public sealed class ReviewlogAbfrageHandler(EinsatzDienst dienst) : IHandler<ReviewlogAbfrage, IReadOnlyList<EinsatzlogDto>>
{
    public async Task<Result<IReadOnlyList<EinsatzlogDto>>> Handle(ReviewlogAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await Reviewhilfe.LadenAsync(dienst, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var e = geladen.Wert.Einsatz;
        var anonym = e.IstAnonymisiert(Anonymisierungsstufen.Anzeige) ? await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct) : null;
        return Result<IReadOnlyList<EinsatzlogDto>>.Erfolg(await Reviewhilfe.LogAsync(dienst, e.Id, anonym, ct));
    }
}
