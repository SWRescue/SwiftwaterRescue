using System.Globalization;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Statusmeldungen und Eintreffzeit (ST-01 bis ST-09): Anfangsstatus beim Einrücken, Automatik nach jeder
/// Standortmeldung (serverseitig, damit Web, native App und Hintergrundstandort gleich wirken) und Auflösen der Ziele.
/// Die Automatik ändert nur Systemstatus; einen von Hand gesetzten eigenen Status lässt sie stehen.
/// </summary>
public sealed class Statusdienst(EinsatzDienst dienst, ILagestand lage, IRoutingdienst? routing = null)
{
    public const string Funktion = "status";

    public static readonly string[] Automatisch = ["travel", "base", "site", "nopos", "lost"];

    public static readonly string[] Zielarten = ["pls", "posten", "standort", "markierung", "punkt", "keins"];

    private static readonly StatustypDto TypVorgabe = new([], 300, 100, 100, 100, true);

    private static readonly TimeSpan RoutingAbstand = TimeSpan.FromSeconds(60);

    private StatusvorgabenDto? _vorgaben;
    private LagestandDto? _stand;
    private Guid _standEinsatz;
    private IReadOnlyList<FesterStandortKurzDto>? _standorte;

    public async Task<StatusvorgabenDto> VorgabenAsync(CancellationToken ct) => _vorgaben ??= await dienst.Einsatzkonfiguration.StatusAsync(ct);

    public static StatustypDto Typ(StatusvorgabenDto v, Guid einsatztypId) => v.Typen.TryGetValue(einsatztypId, out var t) ? t : TypVorgabe;

    /// <summary>Status, die der Einsatztyp anbietet (aktiv, nicht ausgeblendet; Systemstatus immer).</summary>
    public async Task<IReadOnlyList<StatusImEinsatzDto>> ListeAsync(Guid einsatztypId, CancellationToken ct)
    {
        var v = await VorgabenAsync(ct);
        var aus = Typ(v, einsatztypId).Aus;
        return [.. v.Liste.Where(s => s.System || (s.Aktiv && !aus.Contains(s.Code))).Select(s => new StatusImEinsatzDto(s.Code, s.Name, s.Farbe, s.Verfuegbar, s.System))];
    }

    public async Task<string> NameAsync(string code, CancellationToken ct) =>
        (await VorgabenAsync(ct)).Liste.FirstOrDefault(s => s.Code == code)?.Name ?? code;

    /// <summary>Ziel und Anfangsstatus beim Einrücken oder beim Wechsel der Einrückoption (ST-03).</summary>
    public async Task AnfangAsync(Einsatz e, Teilnahme t, EinrueckoptionDto option, CancellationToken ct)
    {
        var v = await VorgabenAsync(ct);
        var ziel = v.Ziele.TryGetValue(option.Code, out var z) ? z : new StatuszielDto(option.StandortTeilen ? "pls" : "keins", null, "keins", null, null);
        var folge = ziel.Folgezielart is "keins" or "" ? null : ziel.Folgezielart;
        t.ZielSetzen(ziel.Zielart, ziel.StandortId, null, null, null, folge, ziel.FolgeStandortId);
        var aktive = (await ListeAsync(e.EinsatztypId, ct)).Select(s => s.Code).ToHashSet();
        var code = ziel.Anfangsstatus is { } a && aktive.Contains(a)
            ? a
            : ziel.Zielart == "keins" ? "site" : option.StandortTeilen ? "travel" : "nopos";
        if (t.Status == "water")
        {
            return;
        }

        if (t.StatusSetzen(code, dienst.Jetzt))
        {
            await LoggenAsync(e.Id, null, t, ct);
        }

        await AutomatikAsync(e, t, null, null, null, ct);
    }

    /// <summary>Teilnahmen von vor dem Einschalten der Funktion erhalten Ziel und Status beim ersten Bedarf.</summary>
    public async Task SicherstellenAsync(Einsatz e, Teilnahme t, CancellationToken ct)
    {
        if (t.Status is not null || !t.Aktiv)
        {
            return;
        }

        var konfig = await dienst.KonfigurationAsync(ct);
        if (konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == t.EinrueckoptionId) is { } option)
        {
            await AnfangAsync(e, t, option, ct);
        }
    }

    /// <summary>
    /// Automatik nach einer Standortmeldung (ST-04, ST-05, ST-09). <paramref name="alteBreite"/> usw. ist der Standort
    /// davor, für die geglättete Geschwindigkeit. Gibt zurück, ob sich der Status geändert hat.
    /// </summary>
    public async Task<bool> AutomatikAsync(Einsatz e, Teilnahme t, double? alteBreite, double? alteLaenge, DateTimeOffset? alteZeit, CancellationToken ct)
    {
        if (t.Status is null)
        {
            return false;
        }

        var jetzt = dienst.Jetzt;
        if (t is { Breite: { } b, Laenge: { } l } && alteBreite is { } ab && alteLaenge is { } al && alteZeit is { } az)
        {
            t.TempoMessen(Geo.Distanz(ab, al, b, l), (jetzt - az).TotalSeconds);
        }

        var ort = await AufloesenAsync(e.Id, t, ct);
        t.ZielOrt(ort?.Breite, ort?.Laenge, ort?.Name);
        if (!Automatisch.Contains(t.Status))
        {
            return false;
        }

        var vorher = t.Status;
        if (t.Breite is not { } breite || t.Laenge is not { } laenge)
        {
            if (t.Status == "travel" && t.EtaQuelle != "manuell")
            {
                t.StatusSetzen("nopos", jetzt);
            }
        }
        else if (ort is null)
        {
            if (t.Status is "nopos" or "travel" or "lost")
            {
                t.StatusSetzen("site", jetzt);
            }
        }
        else
        {
            var v = await VorgabenAsync(ct);
            var typ = Typ(v, e.EinsatztypId);
            var d = Geo.Distanz(breite, laenge, ort.Breite, ort.Laenge);
            var r = Radius(typ, t.Zielart);
            switch (t.Status)
            {
                case "site":
                    if (typ.Warnung && d > 2 * r)
                    {
                        t.StatusSetzen("lost", jetzt);
                    }

                    break;
                case "lost":
                    if (d <= r)
                    {
                        t.StatusSetzen("site", jetzt);
                    }

                    break;
                case "base":
                    if (d > r && t.ZumFolgeziel())
                    {
                        ort = await AufloesenAsync(e.Id, t, ct);
                        t.ZielOrt(ort?.Breite, ort?.Laenge, ort?.Name);
                        t.StatusSetzen(ort is null ? "site" : "travel", jetzt);
                        if (ort is not null)
                        {
                            await EtaAsync(t, v, breite, laenge, ort, ct);
                        }
                    }

                    break;
                default:
                    if (d <= r)
                    {
                        t.StatusSetzen(t.Folgezielart is not null ? "base" : "site", jetzt);
                    }
                    else
                    {
                        t.StatusSetzen("travel", jetzt);
                        await EtaAsync(t, v, breite, laenge, ort, ct);
                    }

                    break;
            }
        }

        if (t.Status == vorher)
        {
            return false;
        }

        await LoggenAsync(e.Id, null, t, ct);
        return true;
    }

    /// <summary>Statuswechsel ins Einsatzlog; <paramref name="akteur"/> leer = automatisch (ST-06).</summary>
    public async Task LoggenAsync(Guid einsatzId, Guid? akteur, Teilnahme t, CancellationToken ct)
    {
        var daten = new Dictionary<string, string>
        {
            ["person"] = await dienst.NameAsync(t.KontoId, ct),
            ["status"] = await NameAsync(t.Status ?? string.Empty, ct),
            ["code"] = t.Status ?? string.Empty,
        };
        if (akteur is null)
        {
            daten["auto"] = "1";
        }

        dienst.Loggen(einsatzId, akteur, "status", daten);
    }

    public sealed record Zielort(double Breite, double Laenge, string? Name);

    /// <summary>Aktuelle Lage des Ziels; leer = kein Ziel (oder nicht auflösbar).</summary>
    public async Task<Zielort?> AufloesenAsync(Guid einsatzId, Teilnahme t, CancellationToken ct)
    {
        switch (t.Zielart)
        {
            case "punkt":
                return t is { ZielBreite: { } pb, ZielLaenge: { } pl } ? new Zielort(pb, pl, t.ZielName) : null;
            case "pls":
                return await PlsAsync(einsatzId, ct);
            case "posten":
                {
                    var stand = await StandAsync(einsatzId, ct);
                    var posten = t.ZielId is { } id
                        ? stand.Markierungen.FirstOrDefault(m => m.Id == id)
                        : t.SpezialrolleId is { } rolle
                            ? stand.Markierungen.FirstOrDefault(m => m.KonzeptId is not null && m.AuftragRolleId == rolle)
                            : null;
                    return posten is null ? await PlsAsync(einsatzId, ct) : Mitte(posten.Punkte, posten.Name);
                }

            case "markierung":
                {
                    var stand = await StandAsync(einsatzId, ct);
                    var m = stand.Markierungen.FirstOrDefault(x => x.Id == t.ZielId);
                    return m is null ? null : Mitte(m.Punkte, m.Name);
                }

            case "standort":
                {
                    var alle = _standorte ??= await lage.FesteStandorteAsync(ct);
                    var s = t.ZielId is { } id
                        ? alle.FirstOrDefault(x => x.Id == id)
                        : t is { Breite: { } b, Laenge: { } l }
                            ? alle.MinBy(x => Geo.Distanz(b, l, x.Breite, x.Laenge))
                            : alle.Count > 0 ? alle[0] : null;
                    return s is null ? null : new Zielort(s.Breite, s.Laenge, s.Name);
                }

            default:
                return null;
        }
    }

    /// <summary>Prüft, ob es das gewählte Ziel gibt (Markierung, Posten, fester Standort).</summary>
    public async Task<bool> ZielGibtEsAsync(Guid einsatzId, string art, Guid? id, CancellationToken ct)
    {
        if (id is null)
        {
            return true;
        }

        return art switch
        {
            "posten" or "markierung" => (await StandAsync(einsatzId, ct)).Markierungen.Any(m => m.Id == id),
            "standort" => (_standorte ??= await lage.FesteStandorteAsync(ct)).Any(s => s.Id == id),
            _ => false,
        };
    }

    private async Task EtaAsync(Teilnahme t, StatusvorgabenDto v, double breite, double laenge, Zielort ort, CancellationToken ct)
    {
        var jetzt = dienst.Jetzt;
        if (v.RoutingArt is { } art && !string.IsNullOrEmpty(v.RoutingUrl) && routing is not null)
        {
            var faellig = t.RoutingZeit is not { } letzte
                || (jetzt - letzte >= RoutingAbstand
                    && (t.RoutingBreite is not { } rb || t.RoutingLaenge is not { } rl || Geo.Distanz(rb, rl, breite, laenge) >= 500));
            if (!faellig && t.EtaQuelle == "routing")
            {
                return;
            }

            if (faellig)
            {
                t.Geroutet(jetzt, breite, laenge);
                var fahrt = await routing.FahrtAsync(art, v.RoutingUrl, breite, laenge, ort.Breite, ort.Laenge, ct);
                if (fahrt is { Ok: true, Sekunden: { } sek })
                {
                    t.EtaSetzen(jetzt.AddSeconds(sek), "routing");
                    return;
                }
            }
        }

        var meter = Geo.Distanz(breite, laenge, ort.Breite, ort.Laenge) * v.Umwegfaktor;
        var bewegt = t.Tempo is >= 1.0;
        var tempo = bewegt ? t.Tempo!.Value : v.RueckfallKmh / 3.6;
        t.EtaSetzen(jetzt.AddSeconds(meter / tempo), bewegt ? "luftlinie" : "schaetzung");
    }

    private static int Radius(StatustypDto typ, string? zielart) => zielart switch
    {
        "pls" => typ.RadiusPls,
        "posten" => typ.RadiusPosten,
        "standort" => typ.RadiusStandort,
        _ => typ.RadiusMarkierung,
    };

    private static Zielort? Mitte(IReadOnlyList<double[]> punkte, string? name)
    {
        var gueltig = punkte.Where(p => p.Length >= 2).ToList();
        return gueltig.Count == 0 ? null : new Zielort(gueltig.Average(p => p[0]), gueltig.Average(p => p[1]), name);
    }

    private async Task<Zielort?> PlsAsync(Guid einsatzId, CancellationToken ct) =>
        (await StandAsync(einsatzId, ct)).Pls is { } p ? new Zielort(p.Breite, p.Laenge, null) : null;

    private async Task<LagestandDto> StandAsync(Guid einsatzId, CancellationToken ct)
    {
        if (_stand is null || _standEinsatz != einsatzId)
        {
            _stand = await lage.StandAsync(einsatzId, ct);
            _standEinsatz = einsatzId;
        }

        return _stand;
    }

    /// <summary>Abbildung für die Lage; «Unterwegs / Ziel unbekannt» sieht nur die Einsatzleitung (ST-09).</summary>
    public static (string? Status, EinsatzzielDto? Ziel) Anzeige(Teilnahme t, bool leitung, bool selbst)
    {
        var status = t.Status == "lost" && !leitung ? "travel" : t.Status;
        var ziel = t.Zielart is null or "keins"
            ? null
            : new EinsatzzielDto(t.Zielart, t.ZielId, t.ZielName, t.ZielBreite, t.ZielLaenge, t.Folgezielart);
        return (status, leitung || selbst || t.Status is not null ? ziel : null);
    }
}

/// <summary>Status setzen oder «Eintreffen in X min» angeben (ST-05, ST-06, ST-07).</summary>
public sealed record StatusSetzenBefehl(Guid Akteur, Guid EinsatzId, StatusSetzenAnfrage Daten);

public sealed class StatusSetzenHandler(EinsatzDienst dienst, Statusdienst status, IEnumerable<IStatusEmpfaenger> empfaenger) : IHandler<StatusSetzenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(StatusSetzenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await StatusZugriff.LadenAsync(dienst, status, anfrage.Akteur, anfrage.EinsatzId, anfrage.Daten.KontoId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var (k, t) = geladen.Wert;
        var d = anfrage.Daten;
        if (d.Code is null && d.EtaMinuten is null)
        {
            return Erledigt.Wert;
        }

        if (d.EtaMinuten is < 0 or > 600)
        {
            return Fehler.Validierung("status.eta_ungueltig", "Eintreffen in 0 bis 600 Minuten.");
        }

        var warImWasser = t.Status == "water";
        var geaendert = false;
        if (d.Code is { } code)
        {
            if ((await status.ListeAsync(k.Einsatz.EinsatztypId, ct)).All(s => s.Code != code))
            {
                return Fehler.Validierung("status.unbekannt", "Diesen Status gibt es hier nicht.");
            }

            geaendert = code == "water" ? t.InsWasser(dienst.Jetzt) : t.StatusSetzen(code, dienst.Jetzt);
            if (geaendert)
            {
                await status.LoggenAsync(k.Einsatz.Id, anfrage.Akteur, t, ct);
            }
        }

        if (d.EtaMinuten is { } minuten)
        {
            t.EtaSetzen(dienst.Jetzt.AddMinutes(minuten), "manuell");
            dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "eta", new Dictionary<string, string>
            {
                ["person"] = await dienst.NameAsync(t.KontoId, ct),
                ["minuten"] = minuten.ToString(CultureInfo.InvariantCulture),
            });
        }

        await dienst.Speicher.SpeichernAsync(ct);
        if (geaendert && warImWasser != (t.Status == "water"))
        {
            foreach (var e in empfaenger)
            {
                await e.WasserAsync(k.Einsatz.Id, t.KontoId, t.Status == "water", anfrage.Akteur, ct);
            }
        }

        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Neues Ziel (ST-08).</summary>
public sealed record ZielSetzenBefehl(Guid Akteur, Guid EinsatzId, ZielSetzenAnfrage Daten);

public sealed class ZielSetzenHandler(EinsatzDienst dienst, Statusdienst status) : IHandler<ZielSetzenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(ZielSetzenBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        if (!Statusdienst.Zielarten.Contains(d.Art))
        {
            return Fehler.Validierung("status.zielart_ungueltig", "Diese Zielart gibt es nicht.");
        }

        var geladen = await StatusZugriff.LadenAsync(dienst, status, anfrage.Akteur, anfrage.EinsatzId, d.KontoId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var (k, t) = geladen.Wert;
        var selbst = t.KontoId == anfrage.Akteur;
        if (selbst && !k.Leitung && d.Art is not ("punkt" or "keins"))
        {
            return EinsatzDienst.KeineLeitung;
        }

        if (d.Art == "punkt" && (d.Breite is null || !Pruefen.Koordinaten(d.Breite, d.Laenge)))
        {
            return Fehler.Validierung("status.punkt_ungueltig", "Ungültiger Punkt.");
        }

        if ((d.Art == "markierung" && d.Id is null) || !await status.ZielGibtEsAsync(k.Einsatz.Id, d.Art, d.Art is "pls" or "punkt" or "keins" ? null : d.Id, ct))
        {
            return Fehler.NichtGefunden("status.ziel_nicht_gefunden", "Dieses Ziel gibt es nicht.");
        }

        var name = d.Name?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 200)] : null;
        var id = d.Art is "posten" or "markierung" or "standort" ? d.Id : null;
        t.ZielSetzen(d.Art, id, d.Art == "punkt" ? d.Breite : null, d.Art == "punkt" ? d.Laenge : null, d.Art == "punkt" ? name : null);
        var ort = await status.AufloesenAsync(k.Einsatz.Id, t, ct);
        t.ZielOrt(ort?.Breite, ort?.Laenge, ort?.Name);

        // Ein neues Ziel beendet «Vor Ort» bzw. die Warnung (ST-09); die Automatik rechnet neu.
        if (t.Status is "site" or "lost" or "base" && ort is not null)
        {
            t.StatusSetzen(t.Breite is null ? "nopos" : "travel", dienst.Jetzt);
            await status.LoggenAsync(k.Einsatz.Id, null, t, ct);
        }

        await status.AutomatikAsync(k.Einsatz, t, null, null, null, ct);
        var person = await dienst.NameAsync(t.KontoId, ct);
        var zielname = t.ZielName ?? d.Art;
        dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "ziel", new Dictionary<string, string> { ["person"] = person, ["art"] = d.Art, ["ziel"] = zielname });
        await dienst.Speicher.SpeichernAsync(ct);
        if (!selbst && d.Art != "keins")
        {
            await dienst.MeldenAsync([t.KontoId], new MeldungDto("ziel", string.Empty, k.Einsatz.Id, "Normal", k.Einsatz.Typname, $"Neues Ziel: {zielname}", k.Einsatz.Typfarbe, null), ct);
        }

        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Wasserzeit gestartet oder beendet: Status «Im Wasser» nachführen (ST-07).</summary>
public sealed class Teilnahmestatus(EinsatzDienst dienst, Statusdienst status) : ITeilnahmestatus
{
    public async Task WasserAsync(Guid einsatzId, Guid kontoId, bool imWasser, Guid? akteur, CancellationToken ct)
    {
        var t = (await dienst.Speicher.TeilnahmenAsync([einsatzId], ct)).FirstOrDefault(x => x.KontoId == kontoId && x.Aktiv);
        if (t?.Status is null)
        {
            return;
        }

        var geaendert = imWasser ? t.InsWasser(dienst.Jetzt) : t.AusDemWasser(dienst.Jetzt);
        if (!geaendert)
        {
            return;
        }

        await status.LoggenAsync(einsatzId, akteur, t, ct);
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
    }
}

internal static class StatusZugriff
{
    public static async Task<Result<(EinsatzKontext K, Teilnahme T)>> LadenAsync(EinsatzDienst dienst, Statusdienst status, Guid akteur, Guid einsatzId, Guid? kontoId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        var funktion = EinsatzDienst.FunktionPruefen(k, Statusdienst.Funktion);
        if (!funktion.IstErfolg)
        {
            return funktion.Fehler;
        }

        if (!k.Einsatz.Laeuft)
        {
            return Einsatz.BeendetFehler();
        }

        var ziel = kontoId ?? akteur;
        if (ziel != akteur && !k.Leitung)
        {
            return EinsatzDienst.KeineLeitung;
        }

        if (ziel == akteur && !k.Teilnehmend)
        {
            return EinsatzDienst.KeineTeilnahme;
        }

        if (k.Aktive.FirstOrDefault(t => t.KontoId == ziel) is not { } t)
        {
            return Fehler.NichtGefunden("einsatz.einsatzkraft_nicht_gefunden", "Diese Person nimmt nicht teil.");
        }

        await status.SicherstellenAsync(k.Einsatz, t, ct);
        return (k, t);
    }
}
