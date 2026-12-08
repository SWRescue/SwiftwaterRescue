using Microsoft.EntityFrameworkCore;
using Swiftwater.Kommunikation.Application;
using Swiftwater.Kommunikation.Domain;

namespace Swiftwater.Kommunikation.Infrastructure.Persistenz;

internal sealed class KommunikationSpeicher(KommunikationDbContext db) : IKommunikationSpeicher
{
    public async Task<Funkeinstellungen> FunkeinstellungenAsync(CancellationToken ct)
    {
        var e = db.Funkeinstellungen.Local.FirstOrDefault() ?? await db.Funkeinstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Funkeinstellungen.Neu();
            db.Funkeinstellungen.Add(e);
        }

        return e;
    }

    public async Task<IReadOnlyList<Kanal>> KanaeleAsync(CancellationToken ct)
    {
        await db.Kanaele.LoadAsync(ct);
        return [.. db.Kanaele.Local];
    }

    public async Task<IReadOnlyList<FunkTyp>> FunkTypenAsync(CancellationToken ct)
    {
        await db.FunkTypen.LoadAsync(ct);
        return [.. db.FunkTypen.Local];
    }

    public async Task<EinsatzFunk?> EinsatzFunkAsync(Guid einsatzId, CancellationToken ct) =>
        db.EinsatzFunk.Local.FirstOrDefault(x => x.EinsatzId == einsatzId) ?? await db.EinsatzFunk.FirstOrDefaultAsync(x => x.EinsatzId == einsatzId, ct);

    public async Task<IReadOnlyList<Durchsage>> DurchsagenAsync(Guid einsatzId, CancellationToken ct)
    {
        await db.Durchsagen.Where(x => x.EinsatzId == einsatzId).LoadAsync(ct);
        return [.. db.Durchsagen.Local.Where(x => x.EinsatzId == einsatzId)];
    }

    public async Task<Durchsage?> DurchsageAsync(Guid id, CancellationToken ct) =>
        db.Durchsagen.Local.FirstOrDefault(x => x.Id == id) ?? await db.Durchsagen.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<Durchsageaufnahme?> AufnahmeAsync(Guid durchsageId, CancellationToken ct) =>
        db.Aufnahmen.AsNoTracking().FirstOrDefaultAsync(x => x.Id == durchsageId, ct);

    public async Task<IReadOnlyList<Stummschaltung>> StummAsync(Guid einsatzId, CancellationToken ct)
    {
        await db.Stummschaltungen.Where(x => x.EinsatzId == einsatzId).LoadAsync(ct);
        return [.. db.Stummschaltungen.Local.Where(x => x.EinsatzId == einsatzId)];
    }

    public async Task<IReadOnlyList<Gastlink>> GastlinksAsync(Guid einsatzId, CancellationToken ct)
    {
        await db.Gastlinks.Where(x => x.EinsatzId == einsatzId).LoadAsync(ct);
        return [.. db.Gastlinks.Local.Where(x => x.EinsatzId == einsatzId)];
    }

    public Task<Gastlink?> GastlinkAsync(string tokenHash, CancellationToken ct) =>
        db.Gastlinks.FirstOrDefaultAsync(x => x.TokenHash == tokenHash, ct);

    public async Task<Mailpostfach> PostfachAsync(CancellationToken ct)
    {
        var p = db.Postfaecher.Local.FirstOrDefault() ?? await db.Postfaecher.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (p is null)
        {
            p = Mailpostfach.Neu();
            db.Postfaecher.Add(p);
        }

        return p;
    }

    public async Task<IReadOnlyList<Mailregel>> MailregelnAsync(CancellationToken ct)
    {
        await db.Mailregeln.LoadAsync(ct);
        return [.. db.Mailregeln.Local];
    }

    public async Task<IReadOnlyList<Maileingang>> MaileingaengeAsync(int anzahl, CancellationToken ct) =>
        await db.Maileingaenge.AsNoTracking().OrderByDescending(x => x.Zeit).ThenByDescending(x => x.Id).Take(anzahl).ToListAsync(ct);

    public async Task<bool> MaileingangBekanntAsync(string kennung, CancellationToken ct) =>
        db.Maileingaenge.Local.Any(x => x.Kennung == kennung) || await db.Maileingaenge.AnyAsync(x => x.Kennung == kennung, ct);

    public async Task MaileingaengeKuerzenAsync(int behalten, CancellationToken ct)
    {
        var grenze = await db.Maileingaenge.OrderByDescending(x => x.Zeit).ThenByDescending(x => x.Id).Skip(behalten).Select(x => (DateTimeOffset?)x.Zeit).FirstOrDefaultAsync(ct);
        if (grenze is { } g)
        {
            await db.Maileingaenge.Where(x => x.Zeit <= g).ExecuteDeleteAsync(ct);
        }
    }

    public async Task<IReadOnlyList<Geraetezustand>> GeraeteAsync(Guid? kontoId, CancellationToken ct)
    {
        var q = db.Geraete.AsQueryable();
        if (kontoId is { } k)
        {
            q = q.Where(x => x.KontoId == k);
        }

        await q.LoadAsync(ct);
        return [.. db.Geraete.Local.Where(x => kontoId is null || x.KontoId == kontoId)];
    }

    public async Task<Erreichbarkeitseinstellungen> ErreichbarkeitAsync(CancellationToken ct)
    {
        var e = db.Erreichbarkeit.Local.FirstOrDefault() ?? await db.Erreichbarkeit.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Erreichbarkeitseinstellungen.Neu();
            db.Erreichbarkeit.Add(e);
        }

        return e;
    }

    public void Hinzufuegen(Kanal kanal) => db.Kanaele.Add(kanal);

    public void Hinzufuegen(FunkTyp typ) => db.FunkTypen.Add(typ);

    public void Hinzufuegen(EinsatzFunk funk) => db.EinsatzFunk.Add(funk);

    public void Hinzufuegen(Durchsage durchsage, Durchsageaufnahme aufnahme)
    {
        db.Durchsagen.Add(durchsage);
        db.Aufnahmen.Add(aufnahme);
    }

    public void Hinzufuegen(Stummschaltung stumm) => db.Stummschaltungen.Add(stumm);

    public void Hinzufuegen(Gastlink link) => db.Gastlinks.Add(link);

    public void Hinzufuegen(Mailregel regel) => db.Mailregeln.Add(regel);

    public void Hinzufuegen(Maileingang eingang) => db.Maileingaenge.Add(eingang);

    public void Hinzufuegen(Geraetezustand geraet) => db.Geraete.Add(geraet);

    public void Entfernen(Stummschaltung stumm) => db.Stummschaltungen.Remove(stumm);

    public void Entfernen(Geraetezustand geraet) => db.Geraete.Remove(geraet);

    public Task AufnahmenLoeschenAsync(IReadOnlyCollection<Guid> durchsagen, CancellationToken ct) =>
        db.Aufnahmen.Where(x => durchsagen.Contains(x.Id)).ExecuteDeleteAsync(ct);

    public Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct) =>
        db.Geraete.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
