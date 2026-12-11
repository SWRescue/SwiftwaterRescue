using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Application.Gemeinsam;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain.Ausbildung;
using Swiftwater.Organisation.Domain.Gruppen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Ausbildung;

internal static class AusbildungRechnen
{
    public static DateOnly Heute(TimeProvider zeit) =>
        DateOnly.FromDateTime(Domain.Verfuegbarkeit.Einsatzfaehigkeit.Ortszeit(zeit.GetUtcNow()));

    public static IReadOnlyCollection<Guid> GruppenVon(Guid kontoId, IEnumerable<Einsatzgruppe> gruppen) =>
        gruppen.Where(g => g.Aktiv && g.Mitglieder.Contains(kontoId)).Select(g => g.Id).ToHashSet();

    public static PersonAusbildungDto Person(Guid kontoId, IReadOnlyList<Faehigkeit> faehigkeiten, IReadOnlyList<Einsatzgruppe> gruppen, IEnumerable<Ausbildungseintrag> eintraege, DateOnly heute)
    {
        var eigene = eintraege.Where(e => e.KontoId == kontoId).ToList();
        var meineGruppen = GruppenVon(kontoId, gruppen);
        var staende = faehigkeiten
            .Where(f => f.Aktiv && f.GiltFuer(meineGruppen))
            .Select(f =>
            {
                var pflicht = f.IstPflicht(meineGruppen);
                var stand = AusbildungStand.Berechnen(f, pflicht, eigene, heute);
                return new StandDto(f.Id, stand.Art.Text(), pflicht, stand.Datum, stand.Ablauf);
            })
            .ToList();
        return new PersonAusbildungDto(kontoId, staende, [.. eigene.OrderByDescending(e => e.Datum).ThenByDescending(e => e.ErfasstAm).Select(e => e.AlsDto())]);
    }

    public static IEnumerable<Faehigkeit> Sortiert(IEnumerable<Faehigkeit> faehigkeiten) =>
        faehigkeiten.OrderBy(f => f.Kategorie ?? string.Empty, StringComparer.CurrentCulture).ThenBy(f => f.Reihenfolge).ThenBy(f => f.Name, StringComparer.CurrentCulture);
}

/// <summary>Katalog der Fähigkeiten (AU-01).</summary>
public sealed record FaehigkeitenAbfrage;

public sealed class FaehigkeitenAbfrageHandler(IOrganisationSpeicher speicher) : IHandler<FaehigkeitenAbfrage, IReadOnlyList<FaehigkeitDto>>
{
    public async Task<Result<IReadOnlyList<FaehigkeitDto>>> Handle(FaehigkeitenAbfrage anfrage, CancellationToken ct)
    {
        var eintraege = await speicher.AusbildungenAsync(null, ct);
        return Result.Erfolg<IReadOnlyList<FaehigkeitDto>>(
            [.. AusbildungRechnen.Sortiert(await speicher.FaehigkeitenAsync(ct)).Select(f => f.AlsDto(eintraege.Count(e => e.FaehigkeitId == f.Id)))]);
    }
}

/// <summary>Fähigkeit anlegen (<see cref="Id"/> leer) oder ändern (AU-01).</summary>
public sealed record FaehigkeitSpeichernBefehl(Guid Akteur, Guid? Id, FaehigkeitSpeichernAnfrage Daten);

public sealed class FaehigkeitSpeichernHandler(IOrganisationSpeicher speicher, IApplikationslog log) : IHandler<FaehigkeitSpeichernBefehl, FaehigkeitDto>
{
    public async Task<Result<FaehigkeitDto>> Handle(FaehigkeitSpeichernBefehl anfrage, CancellationToken ct)
    {
        var daten = Abbildung.FaehigkeitLesen(anfrage.Daten);
        if (!daten.IstErfolg)
        {
            return daten.Fehler;
        }

        var gruppen = (await speicher.GruppenAsync(ct)).Select(g => g.Id).ToHashSet();
        if ((daten.Wert.GiltFuerGruppen ?? []).Concat(daten.Wert.PflichtGruppen ?? []).Any(g => !gruppen.Contains(g)))
        {
            return Fehler.Validierung("faehigkeit.gruppe_unbekannt", "Unbekannte Einsatzgruppe.");
        }

        Faehigkeit faehigkeit;
        if (anfrage.Id is { } id)
        {
            if (await speicher.FaehigkeitAsync(id, ct) is not { } vorhanden)
            {
                return Fehler.NichtGefunden("faehigkeit.nicht_gefunden", "Die Fähigkeit gibt es nicht.");
            }

            var geaendert = vorhanden.Aendern(daten.Wert, anfrage.Daten.Aktiv);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler;
            }

            faehigkeit = vorhanden;
        }
        else
        {
            var neu = Faehigkeit.Anlegen(daten.Wert);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            faehigkeit = neu.Wert;
            speicher.Hinzufuegen(faehigkeit);
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "ausbildung", $"Fähigkeit «{faehigkeit.Name}» {(anfrage.Id is null ? "angelegt" : "geändert")}", anfrage.Akteur, ct);
        var anzahl = (await speicher.AusbildungenAsync(null, ct)).Count(e => e.FaehigkeitId == faehigkeit.Id);
        return faehigkeit.AlsDto(anzahl);
    }
}

/// <summary>
/// Fähigkeit entfernen (AU-01): ohne Einträge gelöscht, mit Einträgen deaktiviert; mit dem Recht «Endgültig
/// löschen» samt Einträgen gelöscht (BE-13).
/// </summary>
public sealed record FaehigkeitEntfernenBefehl(Guid Akteur, Guid Id);

public sealed class FaehigkeitEntfernenHandler(IOrganisationSpeicher speicher, IBerechtigungen berechtigungen, IApplikationslog log) : IHandler<FaehigkeitEntfernenBefehl, EntferntDto>
{
    public async Task<Result<EntferntDto>> Handle(FaehigkeitEntfernenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.FaehigkeitAsync(anfrage.Id, ct) is not { } faehigkeit)
        {
            return Fehler.NichtGefunden("faehigkeit.nicht_gefunden", "Die Fähigkeit gibt es nicht.");
        }

        var eintraege = (await speicher.AusbildungenAsync(null, ct)).Where(e => e.FaehigkeitId == faehigkeit.Id).ToList();
        var endgueltig = (await berechtigungen.ImMandantAsync(anfrage.Akteur, ct)).Hat(Rechte.EndgueltigLoeschen);
        if (eintraege.Count > 0 && !endgueltig)
        {
            faehigkeit.Deaktivieren();
            await speicher.SpeichernAsync(ct);
            await log.SchreibenAsync(Logstufe.Info, "ausbildung", $"Fähigkeit «{faehigkeit.Name}» deaktiviert", anfrage.Akteur, ct);
            return new EntferntDto("deaktiviert");
        }

        foreach (var eintrag in eintraege)
        {
            speicher.Entfernen(eintrag);
        }

        speicher.Entfernen(faehigkeit);
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(
            eintraege.Count > 0 ? Logstufe.Warnung : Logstufe.Info,
            "ausbildung",
            eintraege.Count > 0 ? $"Fähigkeit «{faehigkeit.Name}» mit {eintraege.Count} Einträgen endgültig gelöscht" : $"Fähigkeit «{faehigkeit.Name}» gelöscht",
            anfrage.Akteur,
            ct);
        return new EntferntDto("geloescht");
    }
}

/// <summary>Eigene Ausbildungen (AU-04).</summary>
public sealed record MeineAusbildungAbfrage(Guid Akteur);

public sealed class MeineAusbildungAbfrageHandler(IOrganisationSpeicher speicher, TimeProvider zeit) : IHandler<MeineAusbildungAbfrage, MeineAusbildungDto>
{
    public async Task<Result<MeineAusbildungDto>> Handle(MeineAusbildungAbfrage anfrage, CancellationToken ct)
    {
        var faehigkeiten = AusbildungRechnen.Sortiert(await speicher.FaehigkeitenAsync(ct)).ToList();
        var gruppen = await speicher.GruppenAsync(ct);
        var eintraege = await speicher.AusbildungenAsync(anfrage.Akteur, ct);
        var meineGruppen = AusbildungRechnen.GruppenVon(anfrage.Akteur, gruppen);
        return new MeineAusbildungDto(
            [.. faehigkeiten.Where(f => f.Aktiv && f.GiltFuer(meineGruppen)).Select(f => f.AlsDto(eintraege.Count(e => e.FaehigkeitId == f.Id)))],
            AusbildungRechnen.Person(anfrage.Akteur, faehigkeiten, gruppen, eintraege, AusbildungRechnen.Heute(zeit)));
    }
}

/// <summary>Übersicht Personen × Fähigkeiten (AU-05).</summary>
public sealed record AusbildungUebersichtAbfrage;

public sealed class AusbildungUebersichtAbfrageHandler(IOrganisationSpeicher speicher, IMitgliederVerzeichnis verzeichnis, TimeProvider zeit)
    : IHandler<AusbildungUebersichtAbfrage, AusbildungUebersichtDto>
{
    public async Task<Result<AusbildungUebersichtDto>> Handle(AusbildungUebersichtAbfrage anfrage, CancellationToken ct)
    {
        var faehigkeiten = AusbildungRechnen.Sortiert(await speicher.FaehigkeitenAsync(ct)).ToList();
        var gruppen = await speicher.GruppenAsync(ct);
        var eintraege = await speicher.AusbildungenAsync(null, ct);
        var heute = AusbildungRechnen.Heute(zeit);
        var personen = (await verzeichnis.ImMandantAsync(ct)).Where(m => m.Status == MitgliedStatus.Aktiv).ToList();
        return new AusbildungUebersichtDto(
            [.. faehigkeiten.Select(f => f.AlsDto(eintraege.Count(e => e.FaehigkeitId == f.Id)))],
            [.. personen.Select(p => AusbildungRechnen.Person(p.KontoId, faehigkeiten, gruppen, eintraege, heute))]);
    }
}

/// <summary>Ausbildung erfassen (AU-02): selbst, sofern die Fähigkeit es erlaubt, oder als Verwaltung.</summary>
public sealed record AusbildungErfassenBefehl(Guid Akteur, Guid KontoId, bool Verwaltung, AusbildungErfassenAnfrage Daten);

public sealed class AusbildungErfassenHandler(IOrganisationSpeicher speicher, IMitgliederVerzeichnis verzeichnis, TimeProvider zeit, IApplikationslog log)
    : IHandler<AusbildungErfassenBefehl, AusbildungDto>
{
    public async Task<Result<AusbildungDto>> Handle(AusbildungErfassenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.FaehigkeitAsync(anfrage.Daten.FaehigkeitId, ct) is not { } faehigkeit)
        {
            return Fehler.NichtGefunden("faehigkeit.nicht_gefunden", "Die Fähigkeit gibt es nicht.");
        }

        if (!anfrage.Verwaltung && !faehigkeit.SelbstErfassbar)
        {
            return Fehler.Verboten("ausbildung.nicht_selbst", "Diese Ausbildung erfasst die Verwaltung.");
        }

        if (anfrage.Verwaltung && !(await verzeichnis.ImMandantAsync(ct)).Any(m => m.KontoId == anfrage.KontoId && m.Status != MitgliedStatus.Eingeladen))
        {
            return Fehler.NichtGefunden("mitglied.nicht_gefunden", "Die Person gehört nicht zur Organisation.");
        }

        var neu = Ausbildungseintrag.Erfassen(anfrage.KontoId, faehigkeit, anfrage.Daten.Datum, anfrage.Daten.Bemerkung, anfrage.Akteur, zeit.GetUtcNow());
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        speicher.Hinzufuegen(neu.Wert);
        await speicher.SpeichernAsync(ct);
        if (anfrage.Verwaltung)
        {
            await log.SchreibenAsync(Logstufe.Info, "ausbildung", $"Ausbildung «{faehigkeit.Name}» für eine Person erfasst", anfrage.Akteur, ct);
        }

        return neu.Wert.AlsDto();
    }
}

/// <summary>Ausbildung entfernen (AU-02): selbst erfasste die Person selbst, alle übrigen nur die Verwaltung.</summary>
public sealed record AusbildungEntfernenBefehl(Guid Akteur, Guid KontoId, bool Verwaltung, Guid Id);

public sealed class AusbildungEntfernenHandler(IOrganisationSpeicher speicher) : IHandler<AusbildungEntfernenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(AusbildungEntfernenBefehl anfrage, CancellationToken ct)
    {
        var eintrag = await speicher.AusbildungAsync(anfrage.Id, ct);
        if (eintrag is null || eintrag.KontoId != anfrage.KontoId)
        {
            return Fehler.NichtGefunden("ausbildung.nicht_gefunden", "Den Eintrag gibt es nicht.");
        }

        if (!anfrage.Verwaltung && !eintrag.SelbstErfasst)
        {
            return Fehler.Verboten("ausbildung.nicht_selbst", "Nur selbst erfasste Einträge lassen sich selbst entfernen.");
        }

        speicher.Entfernen(eintrag);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}
