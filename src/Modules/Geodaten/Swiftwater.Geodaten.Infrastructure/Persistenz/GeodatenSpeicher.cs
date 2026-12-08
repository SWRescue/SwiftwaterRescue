using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Swiftwater.Geodaten.Application;
using Swiftwater.Geodaten.Domain;

namespace Swiftwater.Geodaten.Infrastructure.Persistenz;

internal sealed partial class GeodatenSpeicher(
    GeodatenDbContext db,
    DbContextOptions<GeodatenDbContext> optionen,
    TimeProvider zeit,
    ILogger<GeodatenSpeicher> logger) : IGeodatenSpeicher
{
    public async Task<Geodateneinstellungen> EinstellungenAsync(CancellationToken ct)
    {
        if (await db.Einstellungen.FirstOrDefaultAsync(ct) is { } e)
        {
            return e;
        }

        e = Geodateneinstellungen.Standard();
        db.Einstellungen.Add(e);
        return e;
    }

    public Task<Netzeintrag?> NetzAsync(string schluessel, CancellationToken ct) => db.Netze.FirstOrDefaultAsync(n => n.Id == schluessel, ct);

    public void Hinzufuegen(Netzeintrag eintrag) => db.Netze.Add(eintrag);

    public Task<Objektkachel?> KachelAsync(int x, int y, CancellationToken ct)
    {
        var id = Objektkachel.Schluessel(x, y);
        return db.Kacheln.FirstOrDefaultAsync(k => k.Id == id, ct);
    }

    public void Hinzufuegen(Objektkachel kachel) => db.Kacheln.Add(kachel);

    public async Task<IReadOnlyList<Quellenstatistik>> StatistikenAsync(CancellationToken ct) => await db.Statistiken.AsNoTracking().ToListAsync(ct);

    public async Task ZaehlenAsync(string adresse, Herkunft herkunft, bool ok, double ms, string? fehler, CancellationToken ct)
    {
        // Eigener Kontext: zählt sofort, unabhängig von Änderungen, die der Anwendungsfall noch speichert
        try
        {
            await using var eigen = new GeodatenDbContext(optionen);
            var jetzt = zeit.GetUtcNow();
            for (var versuch = 0; versuch < 2; versuch++)
            {
                if (await AktualisierenAsync(eigen, adresse, herkunft, ok, ms, fehler, jetzt, ct) > 0)
                {
                    return;
                }

                var neu = Quellenstatistik.Anlegen(adresse, herkunft);
                neu.Zaehlen(ok, ms, fehler, jetzt);
                eigen.Statistiken.Add(neu);
                try
                {
                    await eigen.SaveChangesAsync(ct);
                    await eigen.Einstellungen.Where(e => e.StatistikSeit == null).ExecuteUpdateAsync(s => s.SetProperty(e => e.StatistikSeit, jetzt), ct);
                    return;
                }
                catch (DbUpdateException)
                {
                    // gleichzeitig angelegt: dann im zweiten Durchgang zählen
                    eigen.ChangeTracker.Clear();
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatistikFehler(logger, ex);
        }
    }

    private static Task<int> AktualisierenAsync(
        GeodatenDbContext eigen, string adresse, Herkunft herkunft, bool ok, double ms, string? fehler, DateTimeOffset jetzt, CancellationToken ct)
    {
        var zeilen = eigen.Statistiken.Where(s => s.Adresse == adresse && s.Herkunft == herkunft);
        if (ok)
        {
            var dauer = (long)Math.Clamp(ms, 0, 600_000);
            return zeilen.ExecuteUpdateAsync(
                s => s.SetProperty(x => x.Nutzungen, x => x.Nutzungen + 1)
                    .SetProperty(x => x.Erfolge, x => x.Erfolge + 1)
                    .SetProperty(x => x.ErfolgMs, x => x.ErfolgMs + dauer)
                    .SetProperty(x => x.LetzterErfolg, jetzt),
                ct);
        }

        var text = string.IsNullOrWhiteSpace(fehler) ? "Fehler" : fehler.Trim();
        text = text.Length > Quellenstatistik.FehlertextMax ? text[..Quellenstatistik.FehlertextMax] : text;
        return zeilen.ExecuteUpdateAsync(
            s => s.SetProperty(x => x.Nutzungen, x => x.Nutzungen + 1)
                .SetProperty(x => x.Fehler, x => x.Fehler + 1)
                .SetProperty(x => x.LetzterFehler, jetzt)
                .SetProperty(x => x.Fehlertext, text),
            ct);
    }

    public Task StatistikLoeschenAsync(CancellationToken ct) => db.Statistiken.ExecuteDeleteAsync(ct);

    public async Task AufraeumenAsync(DateTimeOffset netzeVor, DateTimeOffset kachelnVor, CancellationToken ct)
    {
        await db.Netze.Where(n => n.Zeit < netzeVor).ExecuteDeleteAsync(ct);
        await db.Kacheln.Where(k => k.Zeit < kachelnVor).ExecuteDeleteAsync(ct);
    }

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Statistik der Geodaten-Quellen nicht geschrieben")]
    private static partial void StatistikFehler(ILogger logger, Exception ex);
}
