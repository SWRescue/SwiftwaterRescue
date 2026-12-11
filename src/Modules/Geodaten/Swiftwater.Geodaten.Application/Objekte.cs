using System.Diagnostics;
using System.Text.Json;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Application;

/// <summary>Objekte am Gewässer einer Kachel (KA-16).</summary>
public sealed record ObjektkachelAbfrage(int X, int Y);

public sealed record ObjektartenAbfrage;

/// <summary>
/// Objekte am Gewässer je Kachel von 0,1 Grad: Zwischenspeicher einen Tag, bei Ausfall aller Quellen bis 14 Tage alte Daten.
/// Quellen wie beim Gewässernetz; Overpass fragt hier nur der Server (kein Rückfall im Gerät).
/// </summary>
public sealed class ObjektDienst(
    IGeodatenSpeicher speicher,
    GewaessernetzDienst netz,
    IOverpass overpass,
    IApplikationslog log,
    TimeProvider zeit) : IGeodaten
{
    public static readonly TimeSpan Haltedauer = TimeSpan.FromDays(1);
    public static readonly TimeSpan Rueckfall = TimeSpan.FromDays(14);

    private static readonly SemaphoreSlim[] Sperren = [.. Enumerable.Range(0, 16).Select(_ => new SemaphoreSlim(1, 1))];

    public IReadOnlyList<ObjektartDto> Arten => [.. Objektarten.Alle.Select(a => new ObjektartDto(a.Schluessel, a.Bezeichnung, a.Kuerzel, a.Symbol))];

    public (int X, int Y) KachelVon(double breite, double laenge) => Objektarten.KachelVon(breite, laenge);

    public async Task<Result<GewaessernetzDto>> GewaessernetzAsync(AusschnittAnfrage ausschnitt, CancellationToken ct)
    {
        var a = Abbildung.Ausschnitt(ausschnitt);
        return a.IstErfolg ? await netz.AbfragenAsync(Guid.Empty, a.Wert, ct) : a.Fehler;
    }

    public async Task<Result<ObjektkachelDto>> KachelAsync(int x, int y, CancellationToken ct)
    {
        if (!Objektarten.KachelGueltig(x, y))
        {
            return Fehler.Validierung("geodaten.kachel_ungueltig", "Ungültige Kachel.");
        }

        if (await Frisch(x, y, ct) is { } frisch)
        {
            return Antwort(frisch, false);
        }

        var sperre = Sperren[(uint)HashCode.Combine(x, y) % (uint)Sperren.Length];
        await sperre.WaitAsync(ct);
        try
        {
            if (await Frisch(x, y, ct) is { } inzwischen)
            {
                return Antwort(inzwischen, false);
            }

            var e = await speicher.EinstellungenAsync(ct);
            var rechteck = Objektarten.Kachel(x, y);
            var fehler = new List<string>();
            foreach (var quelle in netz.Quellen(e))
            {
                var uhr = Stopwatch.StartNew();
                try
                {
                    var objekte = quelle == Quelle.Overpass
                        ? await OverpassAsync(e, rechteck, ct)
                        : await netz.Datenbank(quelle)!.ObjekteAsync(rechteck, ct);
                    if (quelle != Quelle.Overpass)
                    {
                        await speicher.ZaehlenAsync(Abbildung.Schluessel(quelle), Herkunft.Server, true, uhr.Elapsed.TotalMilliseconds, null, ct);
                    }

                    var inhalt = JsonSerializer.Serialize(objekte.Select(o => o.AlsDto()).ToList(), Abbildung.Json);
                    var kachel = await speicher.KachelAsync(x, y, ct);
                    if (kachel is null)
                    {
                        kachel = Objektkachel.Anlegen(x, y, inhalt, quelle, zeit.GetUtcNow());
                        speicher.Hinzufuegen(kachel);
                    }
                    else
                    {
                        kachel.Ersetzen(inhalt, quelle, zeit.GetUtcNow());
                    }

                    await speicher.SpeichernAsync(ct);
                    return Antwort(kachel, false);
                }
                catch (QuellenException ex)
                {
                    fehler.Add($"{Abbildung.Schluessel(quelle)}: {ex.Message}");
                    if (quelle != Quelle.Overpass)
                    {
                        await speicher.ZaehlenAsync(Abbildung.Schluessel(quelle), Herkunft.Server, false, uhr.Elapsed.TotalMilliseconds, ex.Message, ct);
                    }
                }
            }

            if (await speicher.KachelAsync(x, y, ct) is { } alt && zeit.GetUtcNow() - alt.Zeit < Rueckfall)
            {
                return Antwort(alt, true);
            }

            var text = fehler.Count > 0 ? string.Join("; ", fehler) : "Keine Quelle für Geodaten eingerichtet.";
            await log.SchreibenAsync(Logstufe.Warnung, "geodaten", $"Geodaten nicht erreichbar (Kachel {x},{y}): {text}", null, ct);
            return Fehler.Konflikt("geodaten.nicht_erreichbar", text);
        }
        finally
        {
            sperre.Release();
        }
    }

    private async Task<Objektkachel?> Frisch(int x, int y, CancellationToken ct) =>
        await speicher.KachelAsync(x, y, ct) is { } k && zeit.GetUtcNow() - k.Zeit < Haltedauer ? k : null;

    private async Task<IReadOnlyList<ObjektAmGewaesser>> OverpassAsync(Geodateneinstellungen e, (double, double, double, double) rechteck, CancellationToken ct)
    {
        QuellenException? letzter = null;
        foreach (var server in e.OverpassAktiv)
        {
            var uhr = Stopwatch.StartNew();
            try
            {
                var elemente = await overpass.AbfragenAsync(server, Objektarten.OverpassAbfrage(rechteck), ct);
                await speicher.ZaehlenAsync(server, Herkunft.Server, true, uhr.Elapsed.TotalMilliseconds, null, ct);
                try
                {
                    return Objektarten.AusOverpass(elemente);
                }
                catch (InvalidOperationException ex)
                {
                    throw new QuellenException(ex.Message, ex);
                }
            }
            catch (QuellenException ex)
            {
                letzter = ex;
                await speicher.ZaehlenAsync(server, Herkunft.Server, false, uhr.Elapsed.TotalMilliseconds, ex.Message, ct);
            }
        }

        throw letzter ?? new QuellenException("Overpass antwortet nicht");
    }

    private static ObjektkachelDto Antwort(Objektkachel k, bool veraltet) =>
        new(k.X, k.Y, JsonSerializer.Deserialize<List<ObjektDto>>(k.Inhalt, Abbildung.Json) ?? [], Abbildung.Schluessel(k.Quelle), k.Zeit, veraltet);
}

public sealed class ObjektkachelAbfrageHandler(ObjektDienst dienst) : IHandler<ObjektkachelAbfrage, ObjektkachelDto>
{
    public Task<Result<ObjektkachelDto>> Handle(ObjektkachelAbfrage anfrage, CancellationToken ct) => dienst.KachelAsync(anfrage.X, anfrage.Y, ct);
}

public sealed class ObjektartenAbfrageHandler : IHandler<ObjektartenAbfrage, IReadOnlyList<ObjektartDto>>
{
    public Task<Result<IReadOnlyList<ObjektartDto>>> Handle(ObjektartenAbfrage anfrage, CancellationToken ct) =>
        Task.FromResult<Result<IReadOnlyList<ObjektartDto>>>(Objektarten.Alle.Select(a => new ObjektartDto(a.Schluessel, a.Bezeichnung, a.Kuerzel, a.Symbol)).ToList());
}
