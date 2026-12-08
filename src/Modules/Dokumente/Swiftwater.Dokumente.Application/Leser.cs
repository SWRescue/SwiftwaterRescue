using Swiftwater.Dokumente.Contracts;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Dokumente.Application;

/// <summary>Ermittelt Einsatzgruppen, Benutzerrollen und Verwaltungsrecht der Personen (je Anfrage zwischengespeichert).</summary>
public sealed class Leserdienst(
    IBerechtigungen berechtigungen,
    IGruppenVerzeichnis gruppen,
    IRollenVerzeichnis rollen,
    IMitgliederVerzeichnis mitglieder)
{
    private IReadOnlyList<GruppeDto>? _gruppen;
    private IReadOnlyList<MitgliedKurz>? _mitglieder;

    public async Task<Leser> LeserAsync(Guid kontoId, CancellationToken ct)
    {
        _gruppen ??= await gruppen.GruppenAsync(ct);
        var b = await berechtigungen.ImMandantAsync(kontoId, ct);
        return new Leser(
            kontoId,
            [.. _gruppen.Where(g => g.Aktiv && g.Mitglieder.Contains(kontoId)).Select(g => g.Id)],
            [.. await rollen.RollenVonAsync(kontoId, ct)],
            b.Hat(Rechte.DokumenteVerwalten));
    }

    /// <summary>Aktive Mitglieder mit Name.</summary>
    public async Task<IReadOnlyList<MitgliedKurz>> MitgliederAsync(CancellationToken ct) =>
        _mitglieder ??= [.. (await mitglieder.ImMandantAsync(ct)).Where(m => m.Status == MitgliedStatus.Aktiv)];

    public async Task<string> NameAsync(Guid? kontoId, CancellationToken ct) =>
        kontoId is { } k ? (await mitglieder.ImMandantAsync(ct)).FirstOrDefault(m => m.KontoId == k)?.Name ?? "?" : string.Empty;

    /// <summary>Alle aktiven Mitglieder als Leser.</summary>
    public async Task<IReadOnlyList<(MitgliedKurz Person, Leser Leser)>> AlleAsync(CancellationToken ct)
    {
        var liste = new List<(MitgliedKurz, Leser)>();
        foreach (var m in await MitgliederAsync(ct))
        {
            liste.Add((m, await LeserAsync(m.KontoId, ct)));
        }

        return liste;
    }
}

/// <summary>Umwandlungen zwischen Domäne und DTOs.</summary>
internal static class Abbildung
{
    public static Zugriff Zugriff(ZugriffDto? z, Zugriff vorgabe) =>
        z is null ? vorgabe : new Zugriff(z.Alle, z.Gruppen ?? [], z.Rollen ?? []);

    public static ZugriffDto Dto(Zugriff z) => new(z.Alle, z.Gruppen, z.Rollen);

    public static Bestaetigung Bestaetigung(BestaetigungDto? b) =>
        b is null ? Domain.Bestaetigung.Ohne : new Bestaetigung(b.Pflicht ?? Domain.Bestaetigung.Keine, Zugriff(b.Zielgruppe, Domain.Zugriff.Niemand), b.FristTage, b.NurWesentlich);

    public static BestaetigungDto Dto(Bestaetigung b) => new(b.Pflicht, Dto(b.Zielgruppe), b.FristTage, b.NurWesentlich);

    public static Eintragswerte Werte(EintragAnfrage a) => new(
        a.Titel,
        a.Beschreibung,
        a.Schlagwoerter ?? [],
        a.UeberpruefenBis,
        a.Aktiv,
        a.Einsatztypen ?? [],
        a.Standorte ?? [],
        a.Inhalt,
        a.Url,
        a.Offline,
        Bestaetigung(a.Bestaetigung));
}

/// <summary>Ablage aus Sicht einer Person: Baum, sichtbare Einträge, laufende Versionen.</summary>
internal sealed class Sicht
{
    private readonly Dictionary<Guid, Dateiversion> _laufend;

    private Sicht(Ablagebaum baum, Leser leser, IReadOnlyList<Dokument> alle, IReadOnlyList<Dateiversion> versionen)
    {
        Baum = baum;
        Leser = leser;
        Alle = alle;
        _laufend = versionen
            .Join(alle, v => v.DokumentId, d => d.Id, (v, d) => (v, d))
            .Where(x => x.v.Nummer == x.d.Version)
            .ToDictionary(x => x.d.Id, x => x.v);
    }

    public Ablagebaum Baum { get; }

    public Leser Leser { get; }

    public IReadOnlyList<Dokument> Alle { get; }

    public static async Task<Sicht> LadenAsync(IDokumenteSpeicher speicher, Leserdienst leser, Guid kontoId, CancellationToken ct) =>
        new(
            new Ablagebaum(await speicher.OrdnerAsync(ct)),
            await leser.LeserAsync(kontoId, ct),
            await speicher.DokumenteAsync(ct),
            await speicher.VersionenAsync(null, ct));

    public Dateiversion? Laufend(Guid dokumentId) => _laufend.GetValueOrDefault(dokumentId);

    public bool Sieht(Dokument d) => Baum.Lesen(d.OrdnerId, Leser) && (d.Aktiv || Baum.Redigieren(d.OrdnerId, Leser));

    public bool Redigiert(Dokument d) => Baum.Redigieren(d.OrdnerId, Leser);

    public IEnumerable<Dokument> Sichtbare => Alle.Where(Sieht);

    public EintragDto Dto(Dokument d, IReadOnlyCollection<Guid> favoriten, IReadOnlyList<Lesebestaetigung> eigene)
    {
        var v = Laufend(d.Id);
        var pflichtig = d.Pflichtig(Leser);
        var b = eigene.FirstOrDefault(x => x.DokumentId == d.Id);
        return new EintragDto(
            d.Id,
            d.OrdnerId,
            d.Art,
            d.Titel,
            d.Beschreibung,
            d.Schlagwoerter,
            d.UeberpruefenBis,
            d.Aktiv,
            d.Einsatztypen,
            d.Standorte,
            d.Url,
            d.Offline,
            d.Version,
            v?.Dateiname,
            v?.Inhaltstyp,
            v?.Groesse,
            v is not null && Dateipruefung.Anzeigen(v.Inhaltstyp),
            Abbildung.Dto(d.Bestaetigung),
            d.Geaendert,
            favoriten.Contains(d.Id),
            pflichtig,
            b is { Version: >= 0 } && d.Bestaetigt(b.Version),
            pflichtig ? d.Frist : null,
            Redigiert(d));
    }

    public OrdnerDto Dto(Ordner o, int? personen) => new(
        o.Id,
        o.ElternId,
        o.Name,
        o.Reihenfolge,
        Abbildung.Dto(o.Lesen),
        Abbildung.Dto(o.Redaktion),
        Abbildung.Dto(o.Vorschlagen),
        o.Teilbar,
        Baum.Eingeschraenkt(o.Id),
        Baum.Redigieren(o.Id, Leser),
        Baum.Vorschlagen(o.Id, Leser),
        Sichtbare.Count(d => d.OrdnerId == o.Id),
        personen);
}
