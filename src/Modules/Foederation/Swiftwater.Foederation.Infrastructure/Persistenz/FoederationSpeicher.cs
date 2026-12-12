using Microsoft.EntityFrameworkCore;
using Swiftwater.Foederation.Application;
using Swiftwater.Foederation.Domain;

namespace Swiftwater.Foederation.Infrastructure.Persistenz;

internal sealed class FoederationSpeicher(FoederationDbContext db) : IFoederationSpeicher
{
    public async Task<IReadOnlyList<Partner>> PartnerAsync(CancellationToken ct) => await db.Partner.ToListAsync(ct);

    public Task<Partner?> PartnerAsync(Guid id, CancellationToken ct) => db.Partner.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Partner?> NachKidAsync(string kid, CancellationToken ct) =>
        db.Partner.FirstOrDefaultAsync(p => p.Art == Partnerart.Extern && p.Kid == kid, ct);

    public Task<Partner?> NachInternerKennungAsync(string kennung, CancellationToken ct) =>
        db.Partner.FirstOrDefaultAsync(p => p.Art == Partnerart.Intern && p.Kennung == kennung, ct);

    public async Task<Foederationseinstellung> EinstellungAsync(CancellationToken ct)
    {
        var e = await db.Einstellungen.FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Foederationseinstellung.Neu();
            db.Einstellungen.Add(e);
        }

        return e;
    }

    public void Hinzufuegen(Partner partner) => db.Partner.Add(partner);

    public void Entfernen(Partner partner) => db.Partner.Remove(partner);

    public async Task<bool> EinmalwertMerkenAsync(string kid, string wert, DateTimeOffset jetzt, CancellationToken ct)
    {
        var grenze = jetzt - (2 * Signatur.Fenster);
        await db.Einmalwerte.Where(e => e.Zeit < grenze).ExecuteDeleteAsync(ct);
        if (await db.Einmalwerte.AnyAsync(e => e.Kid == kid && e.Wert == wert, ct))
        {
            return false;
        }

        var eintrag = Einmalwert.Neu(kid, wert, jetzt);
        db.Einmalwerte.Add(eintrag);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            // Gleichzeitige Wiederholung: der eindeutige Index hat sie abgewiesen
            db.Entry(eintrag).State = EntityState.Detached;
            return false;
        }
    }

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
