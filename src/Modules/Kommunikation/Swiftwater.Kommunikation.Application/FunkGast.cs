using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Kommunikation.Contracts;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Application;

public sealed record GastFunkAbfrage(string Token);

public sealed record GastKonferenzBefehl(string Token);

public sealed record GastDurchsagenAbfrage(string Token);

public sealed record GastDurchsageBefehl(string Token, byte[] Audio, string? Format, int DauerMs, DateTimeOffset? Aufgenommen);

public sealed record GastAufnahmeAbfrage(string Token, Guid DurchsageId);

/// <summary>
/// Funk für Externe über einen Link (FK-10): nur der eine Kanal, ohne Anmeldung, gültig bis zum Einsatzende
/// oder Entfernen. Namen der Einsatzkräfte bleiben verborgen; sichtbar sind Spezialrolle bzw. Einrückoption.
/// </summary>
public sealed class FunkGast(
    IKommunikationSpeicher speicher,
    ISystemstart system,
    IEinsatzZugriff einsaetze,
    IEinsatzkonfiguration konfiguration,
    IGeheimnisschutz schutz,
    IMandantKontext mandant,
    ITranskriptionsauftraege auftraege,
    TimeProvider zeit) :
    IHandler<GastFunkAbfrage, GastFunkDto>,
    IHandler<GastKonferenzBefehl, KonferenzDto>,
    IHandler<GastDurchsagenAbfrage, IReadOnlyList<DurchsageDto>>,
    IHandler<GastDurchsageBefehl, DurchsageDto>,
    IHandler<GastAufnahmeAbfrage, Audiodatei>
{
    public async Task<Result<GastFunkDto>> Handle(GastFunkAbfrage anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Token, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var (link, kanal, k) = r.Wert;
        var konfig = await konfiguration.KonfigurationAsync(ct);
        var typ = await konfiguration.EinsatztypAsync(k.Einsatz.EinsatztypId, ct);
        IReadOnlyList<string> kraefte = [.. k.Hoerende(kanal)
            .Select(x => x.SpezialrolleId is { } rolle
                ? konfig.Spezialrollen.FirstOrDefault(s => s.Id == rolle)?.Name
                : konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == x.EinrueckoptionId)?.Name)
            .OfType<string>()
            .Order(StringComparer.CurrentCulture)];
        return new GastFunkDto(
            typ?.Name ?? string.Empty, kanal.Name, kanal.Id, link.Name, link.Sprechen, k.Einsatz.Laeuft,
            k.KonferenzAn && k.Einsatz.Laeuft, k.DurchsagenAn && k.Einsatz.Laeuft, k.Einstellungen.MaxSekunden, kraefte);
    }

    public async Task<Result<KonferenzDto>> Handle(GastKonferenzBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Token, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var (link, kanal, k) = r.Wert;
        if (!k.Einsatz.Laeuft)
        {
            return Funkregeln.EinsatzBeendet;
        }

        if (!k.KonferenzAn || Funkregeln.Medien(k.Einstellungen, schutz) is not { } m)
        {
            return Funkregeln.KonferenzAus;
        }

        var stumm = (await speicher.StummAsync(k.Einsatz.Id, ct)).Any(s => s.KanalId == kanal.Id && s.Identitaet == link.Identitaet);
        var sprechen = link.Sprechen && !stumm;
        var raum = LivekitToken.Raum(mandant.MandantId.Wert.ToString("N"), k.Einsatz.Id, kanal.Id);
        var token = LivekitToken.Erzeugen(m.Schluessel, m.Geheimnis, link.Identitaet, link.Name, raum, sprechen, zeit.GetUtcNow(), TimeSpan.FromHours(6));
        return new KonferenzDto(Funkregeln.ClientUrl(m.Url), token, raum, link.Identitaet, sprechen);
    }

    public async Task<Result<IReadOnlyList<DurchsageDto>>> Handle(GastDurchsagenAbfrage anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Token, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var (link, kanal, k) = r.Wert;
        return Result.Erfolg<IReadOnlyList<DurchsageDto>>([.. (await speicher.DurchsagenAsync(k.Einsatz.Id, ct))
            .Where(d => d.KanalId == kanal.Id && d.Gesendet >= link.Erstellt.AddHours(-1))
            .OrderBy(d => d.Aufgenommen)
            .Select(d => Funkregeln.Dto(d, k.Alle, false))]);
    }

    public async Task<Result<DurchsageDto>> Handle(GastDurchsageBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Token, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var (link, kanal, k) = r.Wert;
        if (!k.Einsatz.Laeuft)
        {
            return Funkregeln.EinsatzBeendet;
        }

        if (!k.DurchsagenAn)
        {
            return Funkregeln.DurchsagenAus;
        }

        if (!link.Sprechen)
        {
            return Funkregeln.KeinSprechrecht;
        }

        var neu = Durchsage.Neu(new DurchsageNeu(
            k.Einsatz.Id, kanal.Id, null, link.Id, link.Name, anfrage.Audio, anfrage.Format, anfrage.DauerMs, anfrage.Aufgenommen,
            zeit.GetUtcNow(), k.Einstellungen.MaxSekunden, k.Typ.Transkription && k.Einstellungen.TranskriptionEingerichtet));
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        var d = neu.Wert;
        speicher.Hinzufuegen(d, Durchsageaufnahme.Neu(d.Id, anfrage.Audio));
        await speicher.SpeichernAsync(ct);
        await Durchsagen.NachDemSendenAsync(d, kanal, k, null, einsaetze, konfiguration, auftraege, mandant, ct);
        return Funkregeln.Dto(d, k.Alle, false);
    }

    public async Task<Result<Audiodatei>> Handle(GastAufnahmeAbfrage anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Token, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var (_, kanal, k) = r.Wert;
        var d = await speicher.DurchsageAsync(anfrage.DurchsageId, ct);
        if (d is null || d.EinsatzId != k.Einsatz.Id || d.KanalId != kanal.Id || await speicher.AufnahmeAsync(d.Id, ct) is not { } a)
        {
            return Funkregeln.DurchsageFehlt;
        }

        return new Audiodatei(a.Daten, d.Format);
    }

    private async Task<Result<(Gastlink Link, Kanal Kanal, Funkkontext Kontext)>> KontextAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 100)
        {
            return Funkregeln.GastFehlt;
        }

        var link = await speicher.GastlinkAsync(Geheimtoken.Hash(token), ct);
        if (link is null || link.Entfernt is not null || !Geheimtoken.Passt(token, link.TokenHash))
        {
            return Funkregeln.GastFehlt;
        }

        var s = await system.EinsatzAsync(link.EinsatzId, ct);
        if (s is null || !s.Laeuft || !s.Funktionen.Contains(Funkregeln.Funktion))
        {
            return Funkregeln.GastFehlt;
        }

        var e = await speicher.FunkeinstellungenAsync(ct);
        var alle = await Funkregeln.KanaeleAsync(speicher, konfiguration, ct);
        var typ = await Funkregeln.TypAsync(speicher, s.EinsatztypId, ct);
        if (!typ.Externe || alle.FirstOrDefault(x => x.Id == link.KanalId && x.Aktiv) is not { } kanal)
        {
            return Funkregeln.GastFehlt;
        }

        var einsatz = new EinsatzZugriffDto(s.Id, s.EinsatztypId, s.Alarmzeit, s.Laeuft, false, false, s.Funktionen, []);
        var kraefte = await system.EinsatzkraefteAsync(s.Id, ct);
        var rollen = (await konfiguration.KonfigurationAsync(ct)).Spezialrollen;
        var funk = await speicher.EinsatzFunkAsync(s.Id, ct);
        return (link, kanal, new Funkkontext(einsatz, kraefte, null, e, typ, alle, Funkregeln.ImEinsatz(alle, typ, funk), rollen));
    }
}
