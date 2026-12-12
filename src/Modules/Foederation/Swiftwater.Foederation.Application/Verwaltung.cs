using System.Text.Json.Nodes;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Foederation.Domain;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Application;

public sealed record FoederationVerwaltungAbfrage;

public sealed record PartnerSpeichernBefehl(Guid Akteur, Guid? Id, PartnerSpeichernDto Daten);

public sealed record PartnerEntfernenBefehl(Guid Akteur, Guid Id);

public sealed record PartnerTestBefehl(Guid Akteur, Guid Id);

/// <summary>Stiller Test aller aktiven Partner (ER-10); ohne Akteur vom Hintergrunddienst, dann nur wenn fällig.</summary>
public sealed record StillerTestBefehl(Guid? Akteur);

public sealed record PartnertestEinstellenBefehl(Guid Akteur, bool TaeglichTesten);

/// <summary>
/// Verwaltung der Partnerorganisationen (PO-01, PO-03): Vereinbarungen mit Adresse und Schlüssel bzw. mit einem
/// Mandanten derselben Plattform, Freigaben (Einsatzgruppen, Zuordnung der Einsatztypen) und «Verbindung testen».
/// </summary>
public sealed class FoederationVerwaltung(
    IFoederationSpeicher speicher,
    IPartnerKanal kanal,
    IGeheimnisschutz geheimnis,
    IEinsatzkonfiguration konfiguration,
    IGruppenVerzeichnis gruppen,
    IMandantKatalog katalog,
    IMandantKontext mandant,
    IEigeneInstanz instanz,
    IApplikationslog log,
    TimeProvider zeit) :
    IHandler<FoederationVerwaltungAbfrage, FoederationVerwaltungDto>,
    IHandler<PartnerSpeichernBefehl, PartnerGespeichertDto>,
    IHandler<PartnerEntfernenBefehl, Erledigt>,
    IHandler<PartnerTestBefehl, PartnertestDto>,
    IHandler<StillerTestBefehl, FoederationVerwaltungDto>,
    IHandler<PartnertestEinstellenBefehl, FoederationVerwaltungDto>
{
    public const string Logbereich = "foederation";

    private static readonly Fehler Unbekannt = Fehler.NichtGefunden("foederation.partner_unbekannt", "Diese Partnerorganisation gibt es nicht.");

    public async Task<Result<FoederationVerwaltungDto>> Handle(FoederationVerwaltungAbfrage anfrage, CancellationToken ct)
    {
        var eigene = await katalog.NachIdAsync(mandant.MandantId, ct);
        var k = await konfiguration.KonfigurationAsync(ct);
        var typen = k.Einsatztypen.Where(t => t.Aktiv).OrderBy(t => t.Reihenfolge).Select(t => new PartnereintragDto(t.Id.ToString(), t.Name)).ToList();
        var gruppenliste = (await gruppen.GruppenAsync(ct)).Where(g => g.Aktiv).OrderBy(g => g.Name, StringComparer.CurrentCulture)
            .Select(g => new PartnereintragDto(g.Id.ToString(), g.Name)).ToList();
        var partner = (await speicher.PartnerAsync(ct)).OrderBy(p => p.Name, StringComparer.CurrentCulture).Select(Dto).ToList();
        var einstellung = await speicher.EinstellungAsync(ct);
        return new FoederationVerwaltungDto(instanz.Adresse, eigene?.Kennung ?? string.Empty, partner, typen, gruppenliste, einstellung.TaeglichTesten, einstellung.LetzterTest);
    }

    public async Task<Result<FoederationVerwaltungDto>> Handle(PartnertestEinstellenBefehl befehl, CancellationToken ct)
    {
        var e = await speicher.EinstellungAsync(ct);
        e.Setzen(befehl.TaeglichTesten);
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, Logbereich, $"Stiller Test der Partner {(befehl.TaeglichTesten ? "eingeschaltet" : "ausgeschaltet")}.", befehl.Akteur, ct);
        return await Handle(new FoederationVerwaltungAbfrage(), ct);
    }

    /// <summary>
    /// Stiller Test (ER-10): prüft jeden aktiven Partner mit Schlüssel in beide Richtungen; Partner ohne Schlüssel bleiben rot.
    /// Der Hintergrunddienst (ohne Akteur) prüft nur, wenn der Test eingeschaltet und seit einem Tag nicht gelaufen ist.
    /// </summary>
    public async Task<Result<FoederationVerwaltungDto>> Handle(StillerTestBefehl befehl, CancellationToken ct)
    {
        var e = await speicher.EinstellungAsync(ct);
        var jetzt = zeit.GetUtcNow();
        if (befehl.Akteur is null && !e.Faellig(jetzt))
        {
            return await Handle(new FoederationVerwaltungAbfrage(), ct);
        }

        e.Getestet(jetzt);
        await speicher.SpeichernAsync(ct);
        var partner = (await speicher.PartnerAsync(ct)).Where(p => p.Bereit).ToList();
        var rot = 0;
        foreach (var p in partner)
        {
            var (_, _, fehler, _, _) = await TestenAsync(p, ct);
            rot += fehler is null ? 0 : 1;
        }

        await log.SchreibenAsync(
            rot == 0 ? Logstufe.Info : Logstufe.Warnung,
            Logbereich,
            $"Stiller Test: {partner.Count} Partner geprüft, {rot} ohne Verbindung.",
            befehl.Akteur,
            ct);
        return await Handle(new FoederationVerwaltungAbfrage(), ct);
    }

    public async Task<Result<PartnerGespeichertDto>> Handle(PartnerSpeichernBefehl befehl, CancellationToken ct)
    {
        var d = befehl.Daten;
        var eigene = await katalog.NachIdAsync(mandant.MandantId, ct);
        var eigeneKennung = eigene?.Kennung ?? string.Empty;
        Partner p;
        if (befehl.Id is { } id)
        {
            var gefunden = await speicher.PartnerAsync(id, ct);
            if (gefunden is null)
            {
                return Unbekannt;
            }

            p = gefunden;
            var r = p.Aendern(d.Name, d.Adresse ?? string.Empty, d.Kennung, eigeneKennung, d.Aktiv);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }
        }
        else
        {
            var neu = Partner.Neu(d.Name, (Partnerart)d.Art, d.Adresse ?? string.Empty, d.Kennung, eigeneKennung);
            if (!neu.IstErfolg)
            {
                return neu.Fehler!;
            }

            p = neu.Wert!;
            if (!d.Aktiv)
            {
                p.Aendern(d.Name, d.Adresse ?? string.Empty, d.Kennung, eigeneKennung, false);
            }

            speicher.Hinzufuegen(p);
        }

        var alle = await speicher.PartnerAsync(ct);
        if (alle.Any(x => x.Id != p.Id && x.Art == p.Art && x.Kennung == p.Kennung && x.Adresse == p.Adresse))
        {
            return Fehler.Konflikt("foederation.doppelt", "Mit dieser Organisation besteht schon eine Vereinbarung.");
        }

        // Schlüssel: leer = behalten, «neu» = erzeugen und einmal zurückgeben, «-» = entfernen, sonst der erhaltene
        string? neuerSchluessel = null;
        var eingabe = d.Schluessel?.Trim() ?? string.Empty;
        if (p.Art == Partnerart.Extern && eingabe.Length > 0)
        {
            Result r;
            if (eingabe == "-")
            {
                r = p.SchluesselSetzen(null, null);
            }
            else
            {
                var klartext = eingabe == "neu" ? Signatur.NeuerSchluessel() : eingabe;
                if (!Signatur.SchluesselGueltig(klartext))
                {
                    return Fehler.Validierung("foederation.schluessel", "Der Schlüssel hat nicht das erwartete Format (swf1_ und 48 Zeichen).");
                }

                var kid = Signatur.Kid(klartext);
                if (alle.Any(x => x.Id != p.Id && x.Kid == kid))
                {
                    return Fehler.Konflikt("foederation.schluessel_doppelt", "Dieser Schlüssel gehört schon zu einer anderen Partnerorganisation.");
                }

                r = p.SchluesselSetzen(geheimnis.Schuetzen(klartext), kid);
                neuerSchluessel = eingabe == "neu" ? klartext : null;
            }

            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }
        }

        var k = await konfiguration.KonfigurationAsync(ct);
        var eigeneTypen = k.Einsatztypen.Select(t => t.Id).ToHashSet();
        var f = p.FreigabenSetzen(d.AlleGruppen, d.Gruppen ?? [], (d.Typen ?? []).Select(t => new Typzuordnung(t.PartnerTyp, t.EigenerTyp)), eigeneTypen);
        if (!f.IstErfolg)
        {
            return f.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, Logbereich, $"Partnerorganisation «{p.Name}» gespeichert ({(p.Aktiv ? "aktiv" : "gesperrt")}{(neuerSchluessel is null ? string.Empty : ", neuer Schlüssel")}).", befehl.Akteur, ct);
        return new PartnerGespeichertDto(p.Id, neuerSchluessel);
    }

    public async Task<Result<Erledigt>> Handle(PartnerEntfernenBefehl befehl, CancellationToken ct)
    {
        var p = await speicher.PartnerAsync(befehl.Id, ct);
        if (p is null)
        {
            return Unbekannt;
        }

        speicher.Entfernen(p);
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, Logbereich, $"Partnerorganisation «{p.Name}» entfernt.", befehl.Akteur, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<PartnertestDto>> Handle(PartnerTestBefehl befehl, CancellationToken ct)
    {
        var p = await speicher.PartnerAsync(befehl.Id, ct);
        if (p is null)
        {
            return Unbekannt;
        }

        if (!p.Bereit)
        {
            return Fehler.Konflikt("foederation.nicht_bereit", "Die Partnerorganisation ist gesperrt oder hat keinen Schlüssel.");
        }

        var ergebnis = await TestenAsync(p, ct);
        await log.SchreibenAsync(
            ergebnis.Fehler is null ? Logstufe.Info : Logstufe.Warnung,
            Logbereich,
            $"Verbindung zu «{p.Name}» getestet: {(ergebnis.Fehler is null ? "in Ordnung" : ergebnis.Fehler)} ({ergebnis.Ms} ms).",
            befehl.Akteur,
            ct);
        return ergebnis;
    }

    private async Task<PartnertestDto> TestenAsync(Partner p, CancellationToken ct)
    {
        var antwort = await kanal.SendenAsync(p, Begruessung.Route, new JsonObject { ["rueck"] = true }, ct);
        var jetzt = zeit.GetUtcNow();
        var info = antwort.Ok ? Begruessung.Lesen(antwort.Daten, jetzt) : null;
        var rueck = antwort.Daten?["rueck"];
        var zurueck = antwort.Ok && rueck?["ok"]?.GetValue<bool>() == true;
        var fehler = antwort.Ok ? (zurueck ? null : Text(rueck?["fehler"]) ?? "foederation.rueckweg") : antwort.Fehlercode;
        p.Ergebnis(jetzt, fehler, info);
        await speicher.SpeichernAsync(ct);
        return new PartnertestDto(antwort.Ok, zurueck, fehler, antwort.Ms, info is null ? null : InfoDto(info));
    }

    internal static PartnerDto Dto(Partner p) => new(
        p.Id,
        p.Name,
        (PartnerartDto)p.Art,
        p.Adresse,
        p.Kennung,
        p.Aktiv,
        p.SchluesselGesetzt,
        p.AlleGruppen,
        p.Gruppen,
        p.Typen.Select(t => new TypzuordnungDto(t.PartnerTyp, t.EigenerTyp)).ToList(),
        p.Info is null ? null : InfoDto(p.Info),
        p.Geprueft,
        p.Fehler,
        p.Ampel switch
        {
            Partnerampel.Rot => "rot",
            Partnerampel.Gelb => "gelb",
            Partnerampel.Gruen => "gruen",
            _ => null,
        });

    private static PartnerinfoDto InfoDto(Partnerinfo i) => new(
        i.Name,
        i.Version,
        i.Typen.Select(t => new PartnereintragDto(t.Id, t.Name)).ToList(),
        i.Gruppen.Select(t => new PartnereintragDto(t.Id, t.Name)).ToList(),
        i.Stand);

    private static string? Text(JsonNode? n)
    {
        var s = n is JsonValue v && v.TryGetValue<string>(out var t) ? t : null;
        return s is { Length: > 0 and <= 80 } ? s : null;
    }
}
