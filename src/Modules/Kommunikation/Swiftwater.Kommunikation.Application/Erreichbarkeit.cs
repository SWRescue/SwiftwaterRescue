using System.Collections.Concurrent;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Kommunikation.Contracts;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Application;

public sealed record GeraetMeldenBefehl(Guid Akteur, GeraetezustandAnfrage Daten);

public sealed record GeraetQuittierenBefehl(Guid Akteur, QuittungAnfrage Daten);

public sealed record GeraetEntfernenBefehl(Guid Akteur, string Geraet);

public sealed record MeineErreichbarkeitAbfrage(Guid Akteur);

public sealed record ErreichbarkeitAbfrage;

public sealed record ErreichbarkeitseinstellungenBefehl(ErreichbarkeitseinstellungenDto Daten);

public sealed record StillerTestBefehl;

public sealed record ProbealarmBefehl;

/// <summary>Fällige Arbeiten des Mandanten; mit Schlüssel für den Cron-Job, sonst von einer offenen App.</summary>
public sealed record FaelligkeitenBefehl(bool Cron, string? Schluessel);

/// <summary>
/// Erreichbarkeit der nativen Apps (ER-01 bis ER-04, ER-07) und Probealarm (ER-05, ER-06).
/// Rechte der Verwaltung prüfen die Endpunkte.
/// </summary>
public sealed class Erreichbarkeit(
    IKommunikationSpeicher speicher,
    IGeraeteversand versand,
    TimeProvider zeit) :
    IHandler<GeraetMeldenBefehl, Erledigt>,
    IHandler<GeraetQuittierenBefehl, Erledigt>,
    IHandler<GeraetEntfernenBefehl, Erledigt>,
    IHandler<MeineErreichbarkeitAbfrage, MeineErreichbarkeitDto>,
    IHandler<ErreichbarkeitAbfrage, ErreichbarkeitDto>,
    IHandler<ErreichbarkeitseinstellungenBefehl, Erledigt>,
    IHandler<StillerTestBefehl, VersandDto>,
    IHandler<ProbealarmBefehl, VersandDto>
{
    /// <summary>Ortszeit der Organisationen für den Probealarm.</summary>
    public static TimeZoneInfo Zeitzone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    private DateTimeOffset Jetzt => zeit.GetUtcNow();

    public async Task<Result<Erledigt>> Handle(GeraetMeldenBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var g = (await speicher.GeraeteAsync(anfrage.Akteur, ct)).FirstOrDefault(x => x.Geraet == d.Geraet?.Trim());
        var neu = g is null;
        if (g is null)
        {
            var r = Geraetezustand.Neu(anfrage.Akteur, d.Geraet);
            if (!r.IstErfolg)
            {
                return r.Fehler;
            }

            g = r.Wert;
        }

        var m = g.Melden(new Zustandsmeldung(d.Plattform, d.Modell, d.Version, d.Benachrichtigungen, d.Push, d.Standort, d.Kritisch, d.AkkuOptimiert, d.Hintergrund, d.LetzterPush), Jetzt);
        if (!m.IstErfolg)
        {
            return m.Fehler;
        }

        if (neu)
        {
            speicher.Hinzufuegen(g);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(GeraetQuittierenBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.GeraeteAsync(anfrage.Akteur, ct)).FirstOrDefault(x => x.Geraet == anfrage.Daten.Geraet?.Trim()) is not { } g)
        {
            return Fehler.NichtGefunden("geraet.nicht_gefunden", "Dieses Gerät ist nicht gemeldet.");
        }

        g.Quittieren(Jetzt);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(GeraetEntfernenBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.GeraeteAsync(anfrage.Akteur, ct)).FirstOrDefault(x => x.Geraet == anfrage.Geraet) is { } g)
        {
            speicher.Entfernen(g);
            await speicher.SpeichernAsync(ct);
        }

        return Erledigt.Wert;
    }

    public async Task<Result<MeineErreichbarkeitDto>> Handle(MeineErreichbarkeitAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.ErreichbarkeitAsync(ct);
        var geraete = (await speicher.GeraeteAsync(anfrage.Akteur, ct)).Select(g => Dto(g, e)).ToList();
        return new MeineErreichbarkeitDto(geraete.Count == 0 ? "keine" : Ampel.Person(geraete.Select(g => g.Stufe)), geraete, e.NaechsterProbealarm(Jetzt, Zeitzone));
    }

    public async Task<Result<ErreichbarkeitDto>> Handle(ErreichbarkeitAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.ErreichbarkeitAsync(ct);
        var geraete = (await speicher.GeraeteAsync(null, ct)).ToLookup(g => g.KontoId);
        var personen = (await versand.PersonenAsync(ct))
            .Select(p =>
            {
                var eigene = geraete[p.KontoId].Select(g => Dto(g, e)).ToList();
                return new PersonErreichbarkeitDto(p.KontoId, p.Name, p.Gruppen, Ampel.Person(eigene.Select(g => g.Stufe)), eigene);
            })
            .OrderBy(p => p.Stufe switch { Ampel.Rot => 0, Ampel.Gelb => 1, _ => 2 })
            .ThenBy(p => p.Name, StringComparer.CurrentCulture)
            .ToList();
        return new ErreichbarkeitDto(personen, Dto(e), e.LetzterTest, e.NaechsterProbealarm(Jetzt, Zeitzone));
    }

    public async Task<Result<Erledigt>> Handle(ErreichbarkeitseinstellungenBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var e = await speicher.ErreichbarkeitAsync(ct);
        var r = e.Aendern(
            new Erreichbarkeitswerte(d.StillerTest, d.TestTage, d.Mindestversion, d.Probealarm, d.Wochentag, d.Uhrzeit, d.Rhythmus, d.MonatsWoche, d.Stufe, d.Gruppen),
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Jetzt, Zeitzone).Date));
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<VersandDto>> Handle(StillerTestBefehl anfrage, CancellationToken ct) =>
        new VersandDto(await StillerTestAsync(speicher, versand, Jetzt, ct));

    public async Task<Result<VersandDto>> Handle(ProbealarmBefehl anfrage, CancellationToken ct)
    {
        if (await versand.ScharfLaeuftAsync(ct))
        {
            return Fehler.Konflikt("erreichbarkeit.einsatz_laeuft", "Während eines Einsatzes gibt es keinen Probealarm.");
        }

        var e = await speicher.ErreichbarkeitAsync(ct);
        return new VersandDto(await versand.ProbealarmAsync(e.Gruppen, e.Stufe, ct));
    }

    /// <summary>ER-03: stiller Push an alle gemeldeten Geräte; die App quittiert ihn ohne Anzeige.</summary>
    internal static async Task<int> StillerTestAsync(IKommunikationSpeicher speicher, IGeraeteversand versand, DateTimeOffset jetzt, CancellationToken ct)
    {
        var e = await speicher.ErreichbarkeitAsync(ct);
        var geraete = await speicher.GeraeteAsync(null, ct);
        foreach (var g in geraete)
        {
            g.TestSenden(jetzt);
        }

        e.TestGesendet(jetzt);
        await speicher.SpeichernAsync(ct);
        var konten = geraete.Select(g => g.KontoId).Distinct().ToList();
        if (konten.Count > 0)
        {
            await versand.StillerTestAsync(konten, Guid.CreateVersion7(), ct);
        }

        return geraete.Count;
    }

    private GeraetDto Dto(Geraetezustand g, Erreichbarkeitseinstellungen e)
    {
        var (stufe, gruende) = Ampel.Bewerten(g, e.Mindestversion, Jetzt);
        return new GeraetDto(g.Geraet, g.Plattform, g.Modell, g.Version, stufe, gruende, g.Gemeldet, g.TestQuittiert);
    }

    private static ErreichbarkeitseinstellungenDto Dto(Erreichbarkeitseinstellungen e) =>
        new(e.StillerTest, e.TestTage, e.Mindestversion, e.Probealarm, e.Wochentag, e.Uhrzeit, e.Rhythmus, e.MonatsWoche, e.Stufe, e.Gruppen);
}

/// <summary>
/// Fällige Arbeiten ohne Dauerprozess: IMAP-Abruf (EM-07), stiller Test (ER-03), Probealarm (ER-05) und <see cref="IFaelligkeit"/> anderer Module.
/// Offene Apps rufen sie etwa jede Minute auf, ein Cron-Job mit Schlüssel ergänzt; je Mandant läuft höchstens ein Durchgang.
/// </summary>
public sealed class Faelligkeiten(
    IKommunikationSpeicher speicher,
    Mailverarbeitung mail,
    IGeraeteversand versand,
    IMandantKontext mandant,
    TimeProvider zeit,
    IApplikationslog log,
    IEnumerable<IFaelligkeit> weitere) : IHandler<FaelligkeitenBefehl, Erledigt>
{
    private static readonly ConcurrentDictionary<MandantId, SemaphoreSlim> Sperren = new();

    public async Task<Result<Erledigt>> Handle(FaelligkeitenBefehl anfrage, CancellationToken ct)
    {
        if (anfrage.Cron && !Geheimtoken.Passt(anfrage.Schluessel, (await speicher.PostfachAsync(ct)).SchluesselHash))
        {
            return Mailverarbeitung.SchluesselFalsch;
        }

        var sperre = Sperren.GetOrAdd(mandant.MandantId, _ => new SemaphoreSlim(1, 1));
        if (!await sperre.WaitAsync(0, ct))
        {
            return Erledigt.Wert;
        }

        try
        {
            var jetzt = zeit.GetUtcNow();
            var postfach = await speicher.PostfachAsync(ct);
            if (postfach.Faellig(jetzt))
            {
                await mail.AbrufenAsync(ct);
            }

            var e = await speicher.ErreichbarkeitAsync(ct);
            if (e.TestFaellig(jetzt))
            {
                var n = await Erreichbarkeit.StillerTestAsync(speicher, versand, jetzt, ct);
                await log.SchreibenAsync(Logstufe.Info, "erreichbarkeit", $"Stiller Test an {n} Geräte", null, ct);
            }

            if (e.ProbealarmFaellig(jetzt, Erreichbarkeit.Zeitzone) is { } termin)
            {
                // ER-06: läuft ein scharfer Einsatz, entfällt der Probealarm dieses Termins
                e.ProbealarmAusgeloest(termin);
                await speicher.SpeichernAsync(ct);
                if (!await versand.ScharfLaeuftAsync(ct))
                {
                    var n = await versand.ProbealarmAsync(e.Gruppen, e.Stufe, ct);
                    await log.SchreibenAsync(Logstufe.Info, "erreichbarkeit", $"Probealarm an {n} Personen", null, ct);
                }
            }

            // Fälligkeiten anderer Module (z. B. Erinnerungen an Lesebestätigungen)
            foreach (var f in weitere)
            {
                await f.AusfuehrenAsync(jetzt, ct);
            }
        }
        finally
        {
            sperre.Release();
        }

        return Erledigt.Wert;
    }
}
