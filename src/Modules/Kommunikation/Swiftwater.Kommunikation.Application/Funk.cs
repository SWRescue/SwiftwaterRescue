using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Kommunikation.Contracts;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Application;

public sealed record FunkAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record DurchsagenAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record DurchsageSendenBefehl(Guid Akteur, Guid EinsatzId, Guid KanalId, byte[] Audio, string? Format, int DauerMs, DateTimeOffset? Aufgenommen);

public sealed record AufnahmeAbfrage(Guid Akteur, Guid EinsatzId, Guid DurchsageId);

public sealed record EinsatzKanaeleBefehl(Guid Akteur, Guid EinsatzId, EinsatzKanaeleAnfrage Daten);

public sealed record KonferenzBefehl(Guid Akteur, Guid EinsatzId, Guid KanalId);

public sealed record KonferenzBeitrittBefehl(Guid Akteur, Guid EinsatzId, KonferenzBeitrittAnfrage Daten);

public sealed record StummBefehl(Guid Akteur, Guid EinsatzId, StummAnfrage Daten);

public sealed record GastlinkAnlegenBefehl(Guid Akteur, Guid EinsatzId, GastlinkAnfrage Daten);

public sealed record GastlinkEntfernenBefehl(Guid Akteur, Guid EinsatzId, Guid LinkId);

/// <summary>Aufnahme einer Durchsage zum Abspielen.</summary>
public sealed record Audiodatei(byte[] Daten, string Format);

/// <summary>Gemeinsame Regeln des Funks: Kanäle, Rechte je Kanal, Zugänge.</summary>
internal static class Funkregeln
{
    public const string Funktion = "voice";

    public static readonly Fehler FunktionAus = Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");
    public static readonly Fehler KeineLeitung = Fehler.Verboten("einsatz.keine_leitung", "Nur die Einsatzleitung darf das.");
    public static readonly Fehler KeineTeilnahme = Fehler.Verboten("einsatz.keine_teilnahme", "Nur wer teilnimmt, darf das.");
    public static readonly Fehler EinsatzBeendet = Fehler.Konflikt("einsatz.beendet", "Der Einsatz ist beendet.");
    public static readonly Fehler KanalFehlt = Fehler.NichtGefunden("funk.kanal_nicht_gefunden", "Diesen Kanal gibt es im Einsatz nicht.");
    public static readonly Fehler KeinSprechrecht = Fehler.Verboten("funk.kein_sprechrecht", "In diesem Kanal darfst du nicht sprechen.");
    public static readonly Fehler DurchsagenAus = Fehler.Verboten("funk.durchsagen_aus", "Durchsagen sind ausgeschaltet.");
    public static readonly Fehler KonferenzAus = Fehler.Verboten("funk.konferenz_aus", "Die Live-Konferenz ist nicht eingerichtet oder ausgeschaltet.");
    public static readonly Fehler DurchsageFehlt = Fehler.NichtGefunden("funk.durchsage_nicht_gefunden", "Diese Durchsage gibt es nicht.");
    public static readonly Fehler GastFehlt = Fehler.NichtGefunden("funk.gast_nicht_gefunden", "Dieser Link ist ungültig oder abgelaufen.");
    public static readonly Fehler ExterneAus = Fehler.Verboten("funk.externe_aus", "Links für Externe sind beim Einsatztyp nicht erlaubt.");

    /// <summary>Kanäle der Organisation; ohne Kanäle die Vorgaben anlegen: Alle, Leitung und je Spezialrolle ohne Leitungsrechte.</summary>
    public static async Task<IReadOnlyList<Kanal>> KanaeleAsync(IKommunikationSpeicher speicher, IEinsatzkonfiguration konfiguration, CancellationToken ct)
    {
        var kanaele = await speicher.KanaeleAsync(ct);
        if (kanaele.Count > 0)
        {
            return [.. kanaele.OrderBy(k => k.Reihenfolge).ThenBy(k => k.Name, StringComparer.CurrentCulture)];
        }

        var k = await konfiguration.KonfigurationAsync(ct);
        var neu = new List<Kanal> { Kanal.Neu("Alle", Zielgruppe.Jede, Zielgruppe.Jede, 0).Wert, Kanal.Neu("Leitung", Zielgruppe.NurLeitung, Zielgruppe.NurLeitung, 1).Wert };
        foreach (var r in k.Spezialrollen.Where(r => r.Aktiv && !r.Leitung))
        {
            var g = new Zielgruppe(false, true, [r.Id], []);
            if (Kanal.Neu(r.Name, g, g, neu.Count) is { IstErfolg: true } kanal)
            {
                neu.Add(kanal.Wert);
            }
        }

        foreach (var kanal in neu)
        {
            speicher.Hinzufuegen(kanal);
        }

        await speicher.SpeichernAsync(ct);
        return neu;
    }

    /// <summary>Kanäle des Einsatzes: gesetzt im Einsatz, sonst beim Typ, sonst alle aktiven.</summary>
    public static IReadOnlyList<Kanal> ImEinsatz(IReadOnlyList<Kanal> alle, FunkTyp typ, EinsatzFunk? funk)
    {
        var aktive = alle.Where(k => k.Aktiv).ToList();
        var wahl = funk?.Kanaele.Count > 0 ? funk.Kanaele : typ.Kanaele;
        var gewaehlt = aktive.Where(k => wahl.Contains(k.Id)).ToList();
        return gewaehlt.Count > 0 ? gewaehlt : aktive;
    }

    public static async Task<FunkTyp> TypAsync(IKommunikationSpeicher speicher, Guid einsatztypId, CancellationToken ct) =>
        (await speicher.FunkTypenAsync(ct)).FirstOrDefault(t => t.EinsatztypId == einsatztypId) ?? FunkTyp.Neu(einsatztypId);

    public static Medienzugang? Medien(Funkeinstellungen e, IGeheimnisschutz schutz) =>
        e.KonferenzEingerichtet && schutz.Lesen(e.MedienGeheimnis) is { } g ? new Medienzugang(e.MedienUrl!, e.MedienSchluessel!, g) : null;

    public static Transkriptionszugang? Transkription(Funkeinstellungen e, IGeheimnisschutz schutz) =>
        e.TranskriptionEingerichtet ? new Transkriptionszugang(e.TranskriptionUrl!, e.TranskriptionModell ?? "whisper-1", schutz.Lesen(e.TranskriptionSchluessel)) : null;

    /// <summary>Adresse für den Browser (wss://).</summary>
    public static string ClientUrl(string url) => url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "wss://" + url[8..] : url;

    public static DurchsageDto Dto(Durchsage d, IReadOnlyList<Kanal> kanaele, bool mitNamen) => new(
        d.Id, d.KanalId, kanaele.FirstOrDefault(k => k.Id == d.KanalId)?.Name ?? "?", mitNamen ? d.KontoId : null,
        mitNamen || d.GastlinkId is not null ? d.Name : string.Empty, d.GastlinkId is not null, d.Aufgenommen, d.Gesendet, d.DauerMs, d.Aufnahme, d.Transkript, d.TranskriptStand);

    public static GastlinkDto Dto(Gastlink g) => new(g.Id, g.KanalId, g.Name, g.Sprechen, g.Erstellt);

    public static IReadOnlyDictionary<string, string> Werte(params (string Schluessel, string Wert)[] werte) =>
        werte.ToDictionary(w => w.Schluessel, w => w.Wert);
}

/// <summary>Rechte einer Person im Funk eines Einsatzes (FK-02, FK-03).</summary>
internal sealed record Funkkontext(
    EinsatzZugriffDto Einsatz,
    IReadOnlyList<EinsatzkraftStandDto> Kraefte,
    EinsatzkraftStandDto? Ich,
    Funkeinstellungen Einstellungen,
    FunkTyp Typ,
    IReadOnlyList<Kanal> Alle,
    IReadOnlyList<Kanal> Kanaele,
    IReadOnlyList<SpezialrolleDto> Rollen)
{
    public bool Leitung => Einsatz.Leitung;

    public bool Hoert(Kanal k) => Leitung || (Ich is not null && k.Hoert(Ich.Leitung, Ich.SpezialrolleId, Ich.EinrueckoptionId));

    public bool Spricht(Kanal k)
    {
        if (Leitung)
        {
            return true;
        }

        if (Ich is null || !k.Spricht(Ich.Leitung, Ich.SpezialrolleId, Ich.EinrueckoptionId))
        {
            return false;
        }

        return Ich.SpezialrolleId is { } r ? Rollen.FirstOrDefault(x => x.Id == r)?.FunkSenden == true : Einstellungen.SprechenOhneRolle;
    }

    /// <summary>Einsatzkräfte, die den Kanal hören.</summary>
    public IEnumerable<EinsatzkraftStandDto> Hoerende(Kanal k) =>
        Kraefte.Where(x => x.Leitung || k.Hoert(x.Leitung, x.SpezialrolleId, x.EinrueckoptionId));

    public bool DurchsagenAn => Einstellungen.DurchsagenAn && Typ.Durchsagen;

    public bool KonferenzAn => Einstellungen.KonferenzEingerichtet && Typ.Konferenz;
}

/// <summary>Funk im Einsatz: Durchsagen, Live-Konferenz, Kanäle, Stummschalten und Links für Externe (FK-01 bis FK-18).</summary>
public sealed class FunkImEinsatz(
    IKommunikationSpeicher speicher,
    IEinsatzZugriff einsaetze,
    IEinsatzkonfiguration konfiguration,
    IGeheimnisschutz schutz,
    IMandantKontext mandant,
    ILivekitServer livekit,
    ITranskriptionsauftraege auftraege,
    TimeProvider zeit,
    IVerbundZugriff? verbunde = null,
    Foederation.Contracts.IPartnerverzeichnis? partner = null) :
    IHandler<FunkAbfrage, FunkDto>,
    IHandler<DurchsagenAbfrage, IReadOnlyList<DurchsageDto>>,
    IHandler<DurchsageSendenBefehl, DurchsageDto>,
    IHandler<AufnahmeAbfrage, Audiodatei>,
    IHandler<EinsatzKanaeleBefehl, Erledigt>,
    IHandler<KonferenzBefehl, KonferenzDto>,
    IHandler<GemeinsameKonferenzBefehl, KonferenzDto>,
    IHandler<KonferenzBeitrittBefehl, Erledigt>,
    IHandler<StummBefehl, Erledigt>,
    IHandler<GastlinkAnlegenBefehl, GastlinkNeuDto>,
    IHandler<GastlinkEntfernenBefehl, Erledigt>
{
    private DateTimeOffset Jetzt => zeit.GetUtcNow();

    public async Task<Result<FunkDto>> Handle(FunkAbfrage anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        var stumm = await speicher.StummAsync(k.Einsatz.Id, ct);
        var gaeste = k.Leitung ? await speicher.GastlinksAsync(k.Einsatz.Id, ct) : [];
        return new FunkDto(
            true,
            k.DurchsagenAn && k.Einsatz.Laeuft,
            k.KonferenzAn && k.Einsatz.Laeuft,
            k.Typ.Externe && k.Einsatz.Laeuft,
            k.Leitung,
            k.Einstellungen.MaxSekunden,
            k.Einstellungen.Mithoeren,
            [.. k.Kanaele.Where(k.Hoert).Select(x => new FunkKanalDto(x.Id, x.Name, true, k.Spricht(x)))],
            k.Leitung ? [.. k.Alle.Where(x => x.Aktiv).Select(x => new FunkKanalDto(x.Id, x.Name, k.Kanaele.Contains(x), false))] : [],
            [.. stumm.Select(s => $"{s.KanalId:N}:{s.Identitaet}")],
            [.. gaeste.Where(g => g.Entfernt is null).Select(Funkregeln.Dto)]);
    }

    public async Task<Result<IReadOnlyList<DurchsageDto>>> Handle(DurchsagenAbfrage anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        var hoerbar = k.Alle.Where(k.Hoert).Select(x => x.Id).ToHashSet();
        return Result.Erfolg<IReadOnlyList<DurchsageDto>>([.. (await speicher.DurchsagenAsync(k.Einsatz.Id, ct))
            .Where(d => hoerbar.Contains(d.KanalId))
            .OrderBy(d => d.Aufgenommen)
            .Select(d => Funkregeln.Dto(d, k.Alle, true))]);
    }

    public async Task<Result<DurchsageDto>> Handle(DurchsageSendenBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        if (!k.Einsatz.Laeuft)
        {
            return Funkregeln.EinsatzBeendet;
        }

        if (!k.DurchsagenAn)
        {
            return Funkregeln.DurchsagenAus;
        }

        if (k.Kanaele.FirstOrDefault(x => x.Id == anfrage.KanalId) is not { } kanal || !k.Hoert(kanal))
        {
            return Funkregeln.KanalFehlt;
        }

        if (!k.Spricht(kanal))
        {
            return Funkregeln.KeinSprechrecht;
        }

        var transkribieren = k.Typ.Transkription && k.Einstellungen.TranskriptionEingerichtet;
        var neu = Durchsage.Neu(new DurchsageNeu(
            k.Einsatz.Id, kanal.Id, anfrage.Akteur, null, k.Ich?.Name ?? "?", anfrage.Audio, anfrage.Format, anfrage.DauerMs,
            anfrage.Aufgenommen, Jetzt, k.Einstellungen.MaxSekunden, transkribieren));
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        var d = neu.Wert;
        speicher.Hinzufuegen(d, Durchsageaufnahme.Neu(d.Id, anfrage.Audio));
        await speicher.SpeichernAsync(ct);
        await Durchsagen.NachDemSendenAsync(d, kanal, k, anfrage.Akteur, einsaetze, konfiguration, auftraege, mandant, ct);
        return Funkregeln.Dto(d, k.Alle, true);
    }

    public async Task<Result<Audiodatei>> Handle(AufnahmeAbfrage anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        var d = await speicher.DurchsageAsync(anfrage.DurchsageId, ct);
        if (d is null || d.EinsatzId != k.Einsatz.Id || k.Alle.FirstOrDefault(x => x.Id == d.KanalId) is not { } kanal || !k.Hoert(kanal)
            || await speicher.AufnahmeAsync(d.Id, ct) is not { } a)
        {
            return Funkregeln.DurchsageFehlt;
        }

        return new Audiodatei(a.Daten, d.Format);
    }

    public async Task<Result<Erledigt>> Handle(EinsatzKanaeleBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        if (!k.Leitung)
        {
            return Funkregeln.KeineLeitung;
        }

        if (!k.Einsatz.Laeuft)
        {
            return Funkregeln.EinsatzBeendet;
        }

        var ids = (anfrage.Daten.Kanaele ?? []).Where(id => k.Alle.Any(x => x.Id == id && x.Aktiv)).Distinct().ToList();
        if (ids.Count == 0)
        {
            return Fehler.Validierung("funk.kanaele_leer", "Mindestens ein Kanal muss aktiv sein.");
        }

        var funk = await speicher.EinsatzFunkAsync(k.Einsatz.Id, ct);
        if (funk is null)
        {
            funk = EinsatzFunk.Neu(k.Einsatz.Id);
            speicher.Hinzufuegen(funk);
        }

        funk.Setzen(ids);
        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(k.Einsatz.Id, anfrage.Akteur, "funk_kanaele",
            Funkregeln.Werte(("kanaele", string.Join(", ", k.Alle.Where(x => ids.Contains(x.Id)).Select(x => x.Name)))), ct);
        await einsaetze.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<KonferenzDto>> Handle(KonferenzBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        if (!k.Einsatz.Laeuft)
        {
            return Funkregeln.EinsatzBeendet;
        }

        if (!k.KonferenzAn || Funkregeln.Medien(k.Einstellungen, schutz) is not { } m)
        {
            return Funkregeln.KonferenzAus;
        }

        if (k.Kanaele.FirstOrDefault(x => x.Id == anfrage.KanalId) is not { } kanal || !k.Hoert(kanal))
        {
            return Funkregeln.KanalFehlt;
        }

        var identitaet = anfrage.Akteur.ToString("N");
        var stumm = (await speicher.StummAsync(k.Einsatz.Id, ct)).Any(s => s.KanalId == kanal.Id && s.Identitaet == identitaet);
        var sprechen = k.Spricht(kanal) && !stumm;
        var raum = LivekitToken.Raum(mandant.MandantId.Wert.ToString("N"), k.Einsatz.Id, kanal.Id);
        var token = LivekitToken.Erzeugen(m.Schluessel, m.Geheimnis, identitaet, k.Ich?.Name ?? "?", raum, sprechen, Jetzt, TimeSpan.FromHours(6));
        return new KonferenzDto(Funkregeln.ClientUrl(m.Url), token, raum, identitaet, sprechen);
    }

    public async Task<Result<KonferenzDto>> Handle(GemeinsameKonferenzBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        if (!k.Einsatz.Laeuft)
        {
            return Funkregeln.EinsatzBeendet;
        }

        if (!k.Typ.Konferenz)
        {
            return Funkregeln.KonferenzAus;
        }

        if (verbunde is null || partner is null || await verbunde.VerbundAsync(k.Einsatz.Id, ct) is not { Beendet: false } verbund)
        {
            return GemeinsameKonferenz.VerbundFehlt;
        }

        var organisation = await partner.EigenerNameAsync(ct);
        var d = new GemeinsameKonferenz.Daten(verbund.Schluessel, anfrage.Akteur.ToString("N"), $"{k.Ich?.Name ?? "?"} ({organisation})",
            k.Leitung || k.Kanaele.Any(x => k.Hoert(x) && k.Spricht(x)));
        var eigenes = GemeinsameKonferenz.Ausstellen(k.Einstellungen, schutz, d, Jetzt);
        if (verbund.Gastgeber)
        {
            return eigenes ?? await GemeinsameKonferenz.ErfragenAsync(partner, verbund.Partner, d, ct) ?? (Result<KonferenzDto>)Funkregeln.KonferenzAus;
        }

        // Mitglied: zuerst über den Gastgeber (dessen Raum oder ein anderes Mitglied), sonst der eigene Server
        var vermittelt = verbund.GastgeberPartnerId is { } g ? await GemeinsameKonferenz.ErfragenAsync(partner, [g], d, ct) : null;
        return vermittelt ?? eigenes ?? (Result<KonferenzDto>)Funkregeln.KonferenzAus;
    }

    public async Task<Result<Erledigt>> Handle(KonferenzBeitrittBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        if (anfrage.Daten.KanalId == Guid.Empty)
        {
            // PO-09: gemeinsame Konferenz
            await einsaetze.LoggenAsync(k.Einsatz.Id, anfrage.Akteur, anfrage.Daten.Beigetreten ? "konferenz_gemeinsam_beitritt" : "konferenz_gemeinsam_austritt", null, ct);
            return Erledigt.Wert;
        }

        if (k.Kanaele.FirstOrDefault(x => x.Id == anfrage.Daten.KanalId) is not { } kanal || !k.Hoert(kanal))
        {
            return Funkregeln.KanalFehlt;
        }

        // FK-15: Beitritt und Austritt im Einsatzlog
        await einsaetze.LoggenAsync(k.Einsatz.Id, anfrage.Akteur, anfrage.Daten.Beigetreten ? "konferenz_beitritt" : "konferenz_austritt",
            Funkregeln.Werte(("kanal", kanal.Name)), ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(StummBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        if (!k.Leitung)
        {
            return Funkregeln.KeineLeitung;
        }

        var d = anfrage.Daten;
        if (k.Kanaele.FirstOrDefault(x => x.Id == d.KanalId) is not { } kanal)
        {
            return Funkregeln.KanalFehlt;
        }

        var gaeste = await speicher.GastlinksAsync(k.Einsatz.Id, ct);
        var person = k.Kraefte.FirstOrDefault(x => x.KontoId.ToString("N") == d.Identitaet);
        var gast = gaeste.FirstOrDefault(g => g.Identitaet == d.Identitaet && g.Entfernt is null);
        if (person is null && gast is null)
        {
            return Fehler.NichtGefunden("einsatz.einsatzkraft_nicht_gefunden", "Diese Person nimmt nicht teil.");
        }

        var vorhanden = (await speicher.StummAsync(k.Einsatz.Id, ct)).FirstOrDefault(s => s.KanalId == kanal.Id && s.Identitaet == d.Identitaet);
        if (d.Stumm && vorhanden is null)
        {
            speicher.Hinzufuegen(Stummschaltung.Neu(k.Einsatz.Id, kanal.Id, d.Identitaet));
        }
        else if (!d.Stumm && vorhanden is not null)
        {
            speicher.Entfernen(vorhanden);
        }

        await speicher.SpeichernAsync(ct);

        // FK-14: Sprechrecht im laufenden Raum entziehen bzw. zurückgeben; ohne Konferenz gilt es beim nächsten Beitritt
        if (Funkregeln.Medien(k.Einstellungen, schutz) is { } m)
        {
            var darf = person is not null ? Sprechrecht(k, kanal, person) : gast!.Sprechen;
            await livekit.SprechenAsync(m, LivekitToken.Raum(mandant.MandantId.Wert.ToString("N"), k.Einsatz.Id, kanal.Id), d.Identitaet, !d.Stumm && darf, ct);
        }

        await einsaetze.LoggenAsync(k.Einsatz.Id, anfrage.Akteur, d.Stumm ? "funk_stumm" : "funk_laut",
            Funkregeln.Werte(("kanal", kanal.Name), ("person", person?.Name ?? gast!.Name)), ct);
        await einsaetze.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<GastlinkNeuDto>> Handle(GastlinkAnlegenBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        if (!k.Leitung)
        {
            return Funkregeln.KeineLeitung;
        }

        if (!k.Einsatz.Laeuft)
        {
            return Funkregeln.EinsatzBeendet;
        }

        if (!k.Typ.Externe)
        {
            return Funkregeln.ExterneAus;
        }

        if (k.Kanaele.FirstOrDefault(x => x.Id == anfrage.Daten.KanalId) is not { } kanal)
        {
            return Funkregeln.KanalFehlt;
        }

        var token = Geheimtoken.Neu();
        var neu = Gastlink.Neu(k.Einsatz.Id, kanal.Id, anfrage.Daten.Name, anfrage.Daten.Sprechen, Geheimtoken.Hash(token), anfrage.Akteur, Jetzt);
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        speicher.Hinzufuegen(neu.Wert);
        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(k.Einsatz.Id, anfrage.Akteur, "funk_gast",
            Funkregeln.Werte(("kanal", kanal.Name), ("name", neu.Wert.Name), ("sprechen", anfrage.Daten.Sprechen ? "1" : "0")), ct);
        await einsaetze.GeaendertAsync(k.Einsatz.Id, ct);
        return new GastlinkNeuDto(Funkregeln.Dto(neu.Wert), token);
    }

    public async Task<Result<Erledigt>> Handle(GastlinkEntfernenBefehl anfrage, CancellationToken ct)
    {
        var r = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var k = r.Wert;
        if (!k.Leitung)
        {
            return Funkregeln.KeineLeitung;
        }

        if ((await speicher.GastlinksAsync(k.Einsatz.Id, ct)).FirstOrDefault(g => g.Id == anfrage.LinkId && g.Entfernt is null) is not { } link)
        {
            return Funkregeln.GastFehlt;
        }

        link.Entfernen(Jetzt);
        await speicher.SpeichernAsync(ct);
        if (Funkregeln.Medien(k.Einstellungen, schutz) is { } m)
        {
            await livekit.SprechenAsync(m, LivekitToken.Raum(mandant.MandantId.Wert.ToString("N"), k.Einsatz.Id, link.KanalId), link.Identitaet, false, ct);
        }

        await einsaetze.LoggenAsync(k.Einsatz.Id, anfrage.Akteur, "funk_gast_entfernt", Funkregeln.Werte(("name", link.Name)), ct);
        await einsaetze.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }

    private static bool Sprechrecht(Funkkontext k, Kanal kanal, EinsatzkraftStandDto p) => (k with { Ich = p, Einsatz = k.Einsatz with { Leitung = p.Leitung } }).Spricht(kanal);

    private async Task<Result<Funkkontext>> KontextAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(akteur, einsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var einsatz = z.Wert;
        if (!einsatz.FunktionAn(Funkregeln.Funktion))
        {
            return Funkregeln.FunktionAus;
        }

        if (!einsatz.Teilnehmend && !einsatz.Leitung)
        {
            return Funkregeln.KeineTeilnahme;
        }

        var kraefte = await einsaetze.EinsatzkraefteAsync(akteur, einsatzId, ct);
        if (!kraefte.IstErfolg)
        {
            return kraefte.Fehler;
        }

        var e = await speicher.FunkeinstellungenAsync(ct);
        var alle = await Funkregeln.KanaeleAsync(speicher, konfiguration, ct);
        var typ = await Funkregeln.TypAsync(speicher, einsatz.EinsatztypId, ct);
        var funk = await speicher.EinsatzFunkAsync(einsatzId, ct);
        var rollen = (await konfiguration.KonfigurationAsync(ct)).Spezialrollen;
        return new Funkkontext(einsatz, kraefte.Wert, kraefte.Wert.FirstOrDefault(x => x.KontoId == akteur), e, typ, alle, Funkregeln.ImEinsatz(alle, typ, funk), rollen);
    }
}

/// <summary>Gemeinsamer Ablauf nach einer neuen Durchsage: Log, Meldung an die Hörenden, Transkription.</summary>
internal static class Durchsagen
{
    public static async Task NachDemSendenAsync(
        Durchsage d,
        Kanal kanal,
        Funkkontext k,
        Guid? akteur,
        IEinsatzZugriff einsaetze,
        IEinsatzkonfiguration konfiguration,
        ITranskriptionsauftraege auftraege,
        IMandantKontext mandant,
        CancellationToken ct)
    {
        // Das Log trägt nur die Kennung; Transkript und Name liefert die Liste der Durchsagen (Aufbewahrung, FK-09)
        await einsaetze.LoggenAsync(d.EinsatzId, akteur, "durchsage",
            Funkregeln.Werte(("kanal", kanal.Name), ("durchsage", d.Id.ToString()), ("dauer", ((d.DauerMs + 500) / 1000).ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("extern", d.GastlinkId is null ? string.Empty : d.Name)), ct);
        var typ = await konfiguration.EinsatztypAsync(k.Einsatz.EinsatztypId, ct);
        var stufe = k.Typ.Stufe ?? typ?.WirksameStufeNachrichten ?? "Normal";
        var konten = k.Hoerende(kanal).Select(x => x.KontoId).Where(x => x != akteur).ToList();
        if (konten.Count > 0)
        {
            await einsaetze.MeldenAsync(konten, d.EinsatzId, "durchsage", stufe, kanal.Name, d.Name, ct);
        }

        if (d.TranskriptStand == Durchsage.TranskriptOffen)
        {
            auftraege.Einreihen(mandant.MandantId, mandant.Verbindungsname, d.Id);
        }

        await einsaetze.GeaendertAsync(d.EinsatzId, ct);
    }
}
