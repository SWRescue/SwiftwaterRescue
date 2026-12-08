using System.Diagnostics;
using System.Text.Json;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Application;

/// <summary>Gewässernetz eines Ausschnitts für Suchgebiet und Flussdistanz (SG-10, KA-15).</summary>
public sealed record GewaessernetzAbfrage(Guid Akteur, AusschnittAnfrage Ausschnitt);

/// <summary>Ergebnis einer direkten Abfrage des Geräts für den Zwischenspeicher aller (Rückfall).</summary>
public sealed record GewaessernetzMeldenBefehl(Guid Akteur, GewaessernetzMeldenAnfrage Daten);

/// <summary>Ergebnisse der direkten Abfragen des Geräts für die Statistik.</summary>
public sealed record GeraeteergebnisseBefehl(IReadOnlyList<GeraeteergebnisDto> Ergebnisse);

/// <summary>
/// Quellen in der eingestellten Reihenfolge (PostGIS, PostGIS-API, Overpass), Zwischenspeicher mit Haltedauer und abgelaufenen Daten
/// als Rückfall; gleichzeitige gleiche Abfragen warten auf die erste. Antwortet keine Quelle, fragt das Gerät Overpass selbst.
/// </summary>
public sealed class GewaessernetzDienst(
    IGeodatenSpeicher speicher,
    IEnumerable<IDatenbankquelle> datenbankquellen,
    IOverpass overpass,
    IGeraeteanfragen anfragen,
    IApplikationslog log,
    TimeProvider zeit)
{
    /// <summary>Abgelaufene Einträge so lange als Rückfall behalten.</summary>
    public static readonly TimeSpan Rueckfall = TimeSpan.FromDays(7);

    /// <summary>Gewässer des Geräts nur mit mindestens einem Punkt im Ausschnitt plus diesem Rand.</summary>
    public const double GeraeteRandMeter = 5_000;

    private static readonly SemaphoreSlim[] Sperren = [.. Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1))];

    public async Task<Result<GewaessernetzDto>> AbfragenAsync(Guid akteur, Ausschnitt ausschnitt, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var ttl = TimeSpan.FromMinutes(e.CacheMinuten);
        var schluessel = ausschnitt.Schluessel;
        var eintrag = await speicher.NetzAsync(schluessel, ct);
        if (eintrag is not null && zeit.GetUtcNow() - eintrag.Zeit < ttl)
        {
            return Antwort(eintrag, NetzStand.Zwischenspeicher);
        }

        var quellen = Quellen(e).ToList();
        if (quellen.Count == 0)
        {
            return eintrag is not null
                ? Antwort(eintrag, NetzStand.Veraltet)
                : Fehler.Konflikt("geodaten.keine_quelle", "Keine Quelle für das Gewässernetz eingerichtet oder eingeschaltet.");
        }

        var sperre = Sperren[(uint)schluessel.GetHashCode(StringComparison.Ordinal) % (uint)Sperren.Length];
        await sperre.WaitAsync(ct);
        try
        {
            eintrag = await speicher.NetzAsync(schluessel, ct);
            if (eintrag is not null && zeit.GetUtcNow() - eintrag.Zeit < ttl)
            {
                return Antwort(eintrag, NetzStand.Zwischenspeicher);
            }

            if (Random.Shared.Next(50) == 0)
            {
                await speicher.AufraeumenAsync(zeit.GetUtcNow() - (ttl > Rueckfall ? ttl : Rueckfall), zeit.GetUtcNow() - ObjektDienst.Rueckfall, ct);
            }

            var fehler = new List<string>();
            foreach (var quelle in quellen)
            {
                if (await HolenAsync(quelle, e, ausschnitt, fehler, ct) is { } wege)
                {
                    var inhalt = JsonSerializer.Serialize(wege.Select(w => w.AlsDto()).ToList(), Abbildung.Json);
                    if (ttl > TimeSpan.Zero)
                    {
                        if (eintrag is null)
                        {
                            speicher.Hinzufuegen(Netzeintrag.Anlegen(schluessel, inhalt, quelle, zeit.GetUtcNow()));
                        }
                        else
                        {
                            eintrag.Ersetzen(inhalt, quelle, zeit.GetUtcNow());
                        }

                        await speicher.SpeichernAsync(ct);
                    }

                    return new GewaessernetzDto([.. wege.Select(w => w.AlsDto())], NetzStand.Neu, Abbildung.Schluessel(quelle), null, []);
                }
            }

            if (eintrag is not null)
            {
                return Antwort(eintrag, NetzStand.Veraltet);
            }

            if (e.OverpassAktiv.Count > 0)
            {
                anfragen.Merken(akteur, schluessel);
                return new GewaessernetzDto([], NetzStand.Ausstehend, null, ausschnitt.OverpassAbfrage, e.OverpassAktiv);
            }

            return Fehler.Konflikt("geodaten.keine_antwort", "PostGIS bzw. die PostGIS-API antwortet nicht, und Overpass ist ausgeschaltet.");
        }
        finally
        {
            sperre.Release();
        }
    }

    /// <summary>Gewässernetz vom Gerät: nur für eine offene Abfrage dieses Kontos, geprüft und auf den Ausschnitt beschränkt.</summary>
    public async Task<Result<Erledigt>> MeldenAsync(Guid akteur, Ausschnitt ausschnitt, IReadOnlyList<GewaesserwegDto> wege, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        if (e.OverpassAktiv.Count == 0)
        {
            return Erledigt.Wert;
        }

        if (wege.Count > Gewaessernetz.MaxWege)
        {
            return Ungueltig;
        }

        var geprueft = new List<GewaesserwegDto>(wege.Count);
        foreach (var w in wege)
        {
            if (w.Knoten.Count < 2 || w.Knoten.Count != w.Punkte.Count || w.Knoten.Count > 100_000 || !Gewaessernetz.Arten.Contains(w.Art)
                || w.Punkte.Any(p => p.Length != 2 || !new Punkt(p[0], p[1]).Gueltig))
            {
                return Ungueltig;
            }

            if (!w.Punkte.Any(p => ausschnitt.Enthaelt(new Punkt(p[0], p[1]), GeraeteRandMeter)))
            {
                return Fehler.Validierung("geodaten.netz_ausserhalb", "Ungültiges Gewässernetz (ausserhalb des Ausschnitts).");
            }

            geprueft.Add(w with { Name = w.Name is null ? null : Gewaessernetz.Kuerzen(w.Name, Gewaessernetz.NameMax) });
        }

        if (!anfragen.Einloesen(akteur, ausschnitt.Schluessel))
        {
            await log.SchreibenAsync(Logstufe.Warnung, "geodaten", "Gewässernetz vom Gerät abgelehnt (keine offene Abfrage)", akteur, ct);
            return Fehler.Konflikt("geodaten.nicht_erwartet", "Für diese Abfrage wird kein Gewässernetz erwartet.");
        }

        if (e.CacheMinuten == 0)
        {
            return Erledigt.Wert;
        }

        var eintrag = await speicher.NetzAsync(ausschnitt.Schluessel, ct);
        if (eintrag is not null && zeit.GetUtcNow() - eintrag.Zeit < TimeSpan.FromMinutes(e.CacheMinuten))
        {
            return Erledigt.Wert;
        }

        var inhalt = JsonSerializer.Serialize(geprueft, Abbildung.Json);
        if (eintrag is null)
        {
            speicher.Hinzufuegen(Netzeintrag.Anlegen(ausschnitt.Schluessel, inhalt, null, zeit.GetUtcNow()));
        }
        else
        {
            eintrag.Ersetzen(inhalt, null, zeit.GetUtcNow());
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> ErgebnisseAsync(IReadOnlyList<GeraeteergebnisDto> ergebnisse, CancellationToken ct)
    {
        var aktiv = (await speicher.EinstellungenAsync(ct)).OverpassAktiv;
        foreach (var x in ergebnisse.Take(8).Where(x => aktiv.Contains(x.Adresse)))
        {
            await speicher.ZaehlenAsync(x.Adresse, Herkunft.Geraet, x.Ok, Math.Clamp(x.Ms, 0, 120_000), x.Ok ? null : x.Fehler, ct);
            if (!x.Ok)
            {
                await log.SchreibenAsync(Logstufe.Warnung, "geodaten", $"Overpass (vom Gerät gemeldet) ohne Antwort: {x.Adresse}", null, ct);
            }
        }

        return Erledigt.Wert;
    }

    internal IEnumerable<Quelle> Quellen(Geodateneinstellungen e) =>
        e.Reihenfolge.Where(q => q switch
        {
            Quelle.Overpass => e.OverpassAktiv.Count > 0,
            Quelle.PostGis => e.PostGisAn && Datenbank(q)?.Eingerichtet == true,
            _ => e.PostGisApiAn && Datenbank(q)?.Eingerichtet == true,
        });

    internal IDatenbankquelle? Datenbank(Quelle q) => datenbankquellen.FirstOrDefault(d => d.Art == q);

    private async Task<IReadOnlyList<Gewaesserweg>?> HolenAsync(Quelle quelle, Geodateneinstellungen e, Ausschnitt ausschnitt, List<string> fehler, CancellationToken ct)
    {
        if (quelle == Quelle.Overpass)
        {
            foreach (var server in e.OverpassAktiv)
            {
                var uhr = Stopwatch.StartNew();
                try
                {
                    var elemente = await overpass.AbfragenAsync(server, ausschnitt.OverpassAbfrage, ct);
                    await speicher.ZaehlenAsync(server, Herkunft.Server, true, uhr.Elapsed.TotalMilliseconds, null, ct);
                    return Gewaessernetz.AusLinien(elemente.Where(x => x.Typ == "way").Select(x =>
                        new Gewaesserlinie(x.Id, x.Merkmale.GetValueOrDefault("waterway") ?? "", x.Merkmale.GetValueOrDefault("name"), [x.Geometrie])));
                }
                catch (QuellenException ex)
                {
                    fehler.Add(ex.Message);
                    await speicher.ZaehlenAsync(server, Herkunft.Server, false, uhr.Elapsed.TotalMilliseconds, ex.Message, ct);
                    await log.SchreibenAsync(Logstufe.Warnung, "geodaten", $"Overpass ohne Antwort: {server} ({ex.Message})", null, ct);
                }
            }

            return null;
        }

        var db = Datenbank(quelle)!;
        var u = Stopwatch.StartNew();
        try
        {
            var linien = await db.LinienAsync(ausschnitt, ct);
            await speicher.ZaehlenAsync(Abbildung.Schluessel(quelle), Herkunft.Server, true, u.Elapsed.TotalMilliseconds, null, ct);
            return Gewaessernetz.AusLinien(linien);
        }
        catch (QuellenException ex)
        {
            fehler.Add(ex.Message);
            await speicher.ZaehlenAsync(Abbildung.Schluessel(quelle), Herkunft.Server, false, u.Elapsed.TotalMilliseconds, ex.Message, ct);
            await log.SchreibenAsync(Logstufe.Warnung, "geodaten", $"{Abbildung.Schluessel(quelle)} ohne Antwort ({ex.Message})", null, ct);
            return null;
        }
    }

    private static GewaessernetzDto Antwort(Netzeintrag eintrag, NetzStand stand) =>
        new(JsonSerializer.Deserialize<List<GewaesserwegDto>>(eintrag.Inhalt, Abbildung.Json) ?? [], stand,
            eintrag.Quelle is { } q ? Abbildung.Schluessel(q) : "geraet", null, []);

    private static readonly Fehler Ungueltig = Fehler.Validierung("geodaten.netz_ungueltig", "Ungültiges Gewässernetz.");
}

public sealed class GewaessernetzAbfrageHandler(GewaessernetzDienst dienst) : IHandler<GewaessernetzAbfrage, GewaessernetzDto>
{
    public async Task<Result<GewaessernetzDto>> Handle(GewaessernetzAbfrage anfrage, CancellationToken ct)
    {
        var a = Abbildung.Ausschnitt(anfrage.Ausschnitt);
        return a.IstErfolg ? await dienst.AbfragenAsync(anfrage.Akteur, a.Wert, ct) : a.Fehler;
    }
}

public sealed class GewaessernetzMeldenHandler(GewaessernetzDienst dienst) : IHandler<GewaessernetzMeldenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(GewaessernetzMeldenBefehl anfrage, CancellationToken ct)
    {
        var a = Abbildung.Ausschnitt(anfrage.Daten.Ausschnitt);
        return a.IstErfolg ? await dienst.MeldenAsync(anfrage.Akteur, a.Wert, anfrage.Daten.Wege ?? [], ct) : a.Fehler;
    }
}

public sealed class GeraeteergebnisseHandler(GewaessernetzDienst dienst) : IHandler<GeraeteergebnisseBefehl, Erledigt>
{
    public Task<Result<Erledigt>> Handle(GeraeteergebnisseBefehl anfrage, CancellationToken ct) => dienst.ErgebnisseAsync(anfrage.Ergebnisse ?? [], ct);
}
