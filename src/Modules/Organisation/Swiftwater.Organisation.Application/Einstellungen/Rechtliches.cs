using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Einstellungen;

/// <summary>Angaben für Impressum und Datenschutz lesen (Verwaltung «Rechtliches», Recht «legal»).</summary>
public sealed record RechtlichesAbfrage;

/// <summary>Angaben speichern (RC-05).</summary>
public sealed record RechtlichesSpeichernBefehl(Guid Akteur, RechtlichesDto Daten);

/// <summary>Seite «Impressum, Lizenzen &amp; Datenschutz» ohne Anmeldung (RC-01).</summary>
public sealed record RechtlicheSeiteAbfrage;

public sealed class RechtlichesHandler(IOrganisationSpeicher speicher, IEnumerable<IDatenquellen> quellen, IEnumerable<IAufbewahrungsfristen> fristen, IApplikationslog log, TimeProvider zeit)
    : IHandler<RechtlichesAbfrage, RechtlichesDto>,
      IHandler<RechtlichesSpeichernBefehl, RechtlichesDto>,
      IHandler<RechtlicheSeiteAbfrage, RechtlicheSeiteDto>
{
    private static readonly string[] Reihenfolge = ["karte", "geodaten", "helikopter", "hydro"];

    public async Task<Result<RechtlichesDto>> Handle(RechtlichesAbfrage anfrage, CancellationToken ct) => AlsDto(await speicher.RechtlichesAsync(ct));

    public async Task<Result<RechtlichesDto>> Handle(RechtlichesSpeichernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var r = await speicher.RechtlichesAsync(ct);
        var ergebnis = r.Aendern(
            new RechtlicheWerte(d.Name, d.Adresse, d.Kontakt, d.Verantwortlich, d.Datenschutzkontakt, d.Hosting, d.ZusatzImpressum, d.ZusatzDatenschutz, d.Logo),
            zeit.GetUtcNow());
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "rechtliches", "Impressum und Datenschutz geändert", anfrage.Akteur, ct);
        return AlsDto(r);
    }

    public async Task<Result<RechtlicheSeiteDto>> Handle(RechtlicheSeiteAbfrage anfrage, CancellationToken ct)
    {
        var r = await speicher.RechtlichesAsync(ct);
        var liste = new List<Datenquelle>();
        foreach (var q in quellen)
        {
            liste.AddRange(await q.QuellenAsync(ct));
        }

        var sortiert = liste
            .DistinctBy(q => (q.Bereich, q.Name))
            .OrderBy(q => Array.IndexOf(Reihenfolge, q.Bereich) is var i and >= 0 ? i : Reihenfolge.Length)
            .ThenBy(q => q.Name, StringComparer.CurrentCulture)
            .ToList();
        var aufbewahrung = new List<Aufbewahrungsfrist>();
        foreach (var f in fristen)
        {
            aufbewahrung.AddRange(await f.FristenAsync(ct));
        }

        return new RechtlicheSeiteDto(AlsDto(r), sortiert, r.Geaendert, aufbewahrung);
    }

    private static RechtlichesDto AlsDto(RechtlicheAngaben r) =>
        new(r.Name, r.Adresse, r.Kontakt, r.Verantwortlich, r.Datenschutzkontakt, r.Hosting, r.ZusatzImpressum, r.ZusatzDatenschutz, r.Logo);
}
