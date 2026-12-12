using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Application.Ausbildung;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain.Verfuegbarkeit;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Verfuegbarkeit;

/// <summary>
/// Kalender (EI-40): eigene Abwesenheiten, regelmässige Einsatzzeiten je Tag und ablaufende eigene Ausbildungen;
/// mit «Alle» und dem Recht «Abwesenheiten verwalten» die Abwesenheiten aller Personen; dazu die Einträge der anderen
/// Module über <see cref="IKalenderQuelle"/> (Einsätze, Übungen, Fahrzeugkontrollen). Zeitraum höchstens 62 Tage.
/// </summary>
public sealed record KalenderAbfrage(Guid Akteur, DateOnly Von, DateOnly Bis, bool Alle);

public sealed class KalenderAbfrageHandler(
    IVerfuegbarkeitSpeicher verfuegbarkeit,
    IOrganisationSpeicher organisation,
    IMitgliederVerzeichnis verzeichnis,
    IBerechtigungen berechtigungen,
    IMandantKontext mandant,
    IEnumerable<IKalenderQuelle> quellen,
    TimeProvider zeit) : IHandler<KalenderAbfrage, IReadOnlyList<KalenderEintragDto>>
{
    public const int MaxTage = 62;

    public async Task<Result<IReadOnlyList<KalenderEintragDto>>> Handle(KalenderAbfrage anfrage, CancellationToken ct)
    {
        if (anfrage.Bis < anfrage.Von || anfrage.Bis.DayNumber - anfrage.Von.DayNumber > MaxTage)
        {
            return Fehler.Validierung("kalender.zeitraum_ungueltig", $"Zeitraum von–bis, höchstens {MaxTage} Tage.");
        }

        var alle = anfrage.Alle && (await berechtigungen.ImMandantAsync(anfrage.Akteur, ct)).Hat(Rechte.AbwesenheitenVerwalten);
        var konten = alle
            ? (await verzeichnis.ImMandantAsync(ct)).Where(m => m.Status == MitgliedStatus.Aktiv).Select(m => m.KontoId).ToList()
            : [anfrage.Akteur];
        var beginn = Utc(anfrage.Von);
        var ende = Utc(anfrage.Bis.AddDays(1));
        var eintraege = new List<KalenderEintragDto>();

        foreach (var a in await verfuegbarkeit.AbwesenheitenAsync(konten, beginn, ct))
        {
            if (a.GiltIn(mandant.MandantId) && a.Ueberschneidet(beginn, ende))
            {
                eintraege.Add(new("abwesenheit", a.KontoId, a.Von, a.Bis, a.Art == AbwesenheitArt.Ausgesetzt ? "ausgesetzt" : "abwesend", a.Bemerkung, null));
            }
        }

        foreach (var r in await verfuegbarkeit.RegelnAsync([anfrage.Akteur], ct))
        {
            if (!r.GiltIn(mandant.MandantId))
            {
                continue;
            }

            for (var tag = anfrage.Von; tag <= anfrage.Bis; tag = tag.AddDays(1))
            {
                if (!r.HatTag(tag.DayOfWeek))
                {
                    continue;
                }

                var von = Utc(tag, r.Von ?? TimeOnly.MinValue);
                var bisTag = r.Von is { } v && r.Bis is { } b && b < v ? tag.AddDays(1) : tag;
                var bis = r.Bis is { } e ? Utc(bisTag, e) : Utc(tag.AddDays(1));
                eintraege.Add(new("regel", r.KontoId, von, bis, r.Art == RegelArt.Einsatzzeit ? "einsatzzeit" : "ausgesetzt", r.Bemerkung, null));
            }
        }

        var faehigkeiten = await organisation.FaehigkeitenAsync(ct);
        var gruppen = await organisation.GruppenAsync(ct);
        var person = AusbildungRechnen.Person(anfrage.Akteur, faehigkeiten, gruppen, await organisation.AusbildungenAsync(anfrage.Akteur, ct), AusbildungRechnen.Heute(zeit));
        foreach (var stand in person.Staende.Where(s => s.Ablauf is { } a && a >= anfrage.Von && a <= anfrage.Bis))
        {
            var name = faehigkeiten.First(f => f.Id == stand.FaehigkeitId).Name;
            eintraege.Add(new("ausbildung", anfrage.Akteur, Utc(stand.Ablauf!.Value), null, name, null, stand.Stand));
        }

        foreach (var q in quellen)
        {
            eintraege.AddRange(await q.EintraegeAsync(anfrage.Akteur, beginn, ende, ct));
        }

        return Result.Erfolg<IReadOnlyList<KalenderEintragDto>>([.. eintraege.OrderBy(e => e.Von)]);
    }

    private static DateTimeOffset Utc(DateOnly tag, TimeOnly uhrzeit = default)
    {
        var lokal = tag.ToDateTime(uhrzeit, DateTimeKind.Unspecified);
        while (Einsatzfaehigkeit.Zeitzone.IsInvalidTime(lokal))
        {
            lokal = lokal.AddMinutes(30);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(lokal, Einsatzfaehigkeit.Zeitzone), TimeSpan.Zero);
    }
}
