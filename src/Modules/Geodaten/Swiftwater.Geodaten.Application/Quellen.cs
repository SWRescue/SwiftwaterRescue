using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Application;

public sealed record QuellenAbfrage;

public sealed record QuellenAendernBefehl(Guid Akteur, GeodatenQuellenAnfrage Daten);

public sealed record StatistikAbfrage;

public sealed record StatistikZuruecksetzenBefehl(Guid Akteur);

public sealed record QuellentestBefehl(string Quelle, QuellentestAnfrage Daten);

/// <summary>Verwaltung der Geodaten-Quellen der Plattform (KA-15); nur Plattform-Administration.</summary>
public sealed class QuellenHandler(IGeodatenSpeicher speicher, IEnumerable<IDatenbankquelle> quellen, IApplikationslog log, TimeProvider zeit)
    : IHandler<QuellenAbfrage, GeodatenQuellenDto>,
      IHandler<QuellenAendernBefehl, GeodatenQuellenDto>,
      IHandler<StatistikAbfrage, QuellenstatistikDto>,
      IHandler<StatistikZuruecksetzenBefehl, Erledigt>,
      IHandler<QuellentestBefehl, QuellentestDto>
{
    /// <summary>Beispielabfrage ohne Angabe: Bern.</summary>
    public static readonly Punkt Bern = new(46.948, 7.4474);

    public async Task<Result<GeodatenQuellenDto>> Handle(QuellenAbfrage anfrage, CancellationToken ct) => Dto(await speicher.EinstellungenAsync(ct));

    public async Task<Result<GeodatenQuellenDto>> Handle(QuellenAendernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var reihenfolge = new List<Quelle>();
        foreach (var s in d.Reihenfolge ?? [])
        {
            if (Abbildung.AusSchluessel(s) is not { } q)
            {
                return Fehler.Validierung("geodaten.quelle_unbekannt", $"Unbekannte Quelle «{s}».");
            }

            reihenfolge.Add(q);
        }

        var e = await speicher.EinstellungenAsync(ct);
        var ergebnis = e.Aendern(reihenfolge, d.PostGisAn, d.PostGisApiAn, d.OverpassAn, d.OverpassServer ?? [], d.OverpassAus ?? [], d.CacheMinuten);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "geodaten", "Geodaten-Quellen geändert", anfrage.Akteur, ct);
        return Dto(e);
    }

    public async Task<Result<QuellenstatistikDto>> Handle(StatistikAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var zeilen = (await speicher.StatistikenAsync(ct))
            .OrderBy(s => s.Adresse, StringComparer.Ordinal).ThenBy(s => s.Herkunft)
            .Select(s => new StatistikZeileDto(s.Adresse, s.Herkunft == Herkunft.Server ? "server" : "geraet", s.Nutzungen, s.Erfolge, s.Fehler,
                s.Erfolge > 0 ? (int)(s.ErfolgMs / s.Erfolge) : null, s.LetzterErfolg, s.LetzterFehler, s.Fehlertext))
            .ToList();
        return new QuellenstatistikDto(e.StatistikSeit, zeilen);
    }

    public async Task<Result<Erledigt>> Handle(StatistikZuruecksetzenBefehl anfrage, CancellationToken ct)
    {
        await speicher.StatistikLoeschenAsync(ct);
        (await speicher.EinstellungenAsync(ct)).StatistikZurueckgesetzt(zeit.GetUtcNow());
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "geodaten", "Statistik der Geodaten-Quellen zurückgesetzt", anfrage.Akteur, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<QuellentestDto>> Handle(QuellentestBefehl anfrage, CancellationToken ct)
    {
        if (Abbildung.AusSchluessel(anfrage.Quelle) is not { } art || art == Quelle.Overpass || quellen.FirstOrDefault(q => q.Art == art) is not { } quelle)
        {
            return Fehler.NichtGefunden("geodaten.quelle_unbekannt", "Diese Quelle gibt es nicht.");
        }

        if (!quelle.Eingerichtet)
        {
            return new QuellentestDto(false, "Nicht eingerichtet: Verbindung bzw. Adresse fehlt in der Konfiguration des Servers.", null, null, null, null, 0, [], 0, null);
        }

        var punkt = anfrage.Daten is { Breite: { } b, Laenge: { } l } && new Punkt(b, l).Gueltig ? new Punkt(b, l) : Bern;
        return await quelle.TestenAsync(punkt, ct);
    }

    private GeodatenQuellenDto Dto(Geodateneinstellungen e) =>
        new([.. e.Reihenfolge.Select(Abbildung.Schluessel)],
            Beschreibung(Quelle.PostGis, e.PostGisAn),
            Beschreibung(Quelle.PostGisApi, e.PostGisApiAn),
            new OverpassQuelleDto(e.OverpassAn, e.OverpassServer, e.OverpassAus, Geodateneinstellungen.StandardServer),
            e.CacheMinuten);

    private DatenbankquelleDto Beschreibung(Quelle art, bool an) =>
        quellen.FirstOrDefault(q => q.Art == art)?.Beschreibung(an) ?? new DatenbankquelleDto(false, an, null, "", "", false);
}
