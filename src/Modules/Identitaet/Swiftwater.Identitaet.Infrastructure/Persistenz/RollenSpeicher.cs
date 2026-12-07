using Microsoft.EntityFrameworkCore;
using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Rollen;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Organisation;

namespace Swiftwater.Identitaet.Infrastructure.Persistenz;

internal sealed class RollenSpeicher(RollenDbContext db) : IRollenSpeicher
{
    public async Task<IReadOnlyList<Benutzerrolle>> RollenAsync(CancellationToken ct) =>
        await db.Rollen.OrderByDescending(r => r.IstSystemadministrator).ThenBy(r => r.Name).ToListAsync(ct);

    public Task<Benutzerrolle?> RolleAsync(Guid id, CancellationToken ct) =>
        db.Rollen.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<Benutzerrolle> SystemadministratorAsync(CancellationToken ct)
    {
        if (await db.Rollen.FirstOrDefaultAsync(r => r.IstSystemadministrator, ct) is { } vorhanden)
        {
            return vorhanden;
        }

        var neu = Benutzerrolle.Systemadministrator();
        db.Rollen.Add(neu);
        try
        {
            await db.SaveChangesAsync(ct);
            return neu;
        }
        catch (DbUpdateException)
        {
            // Gleichzeitig angelegt (eindeutiger Index): die andere verwenden
            db.Entry(neu).State = EntityState.Detached;
            return await db.Rollen.FirstAsync(r => r.IstSystemadministrator, ct);
        }
    }

    public async Task<IReadOnlyList<Rollenzuweisung>> ZuweisungenAsync(CancellationToken ct) =>
        await db.Zuweisungen.ToListAsync(ct);

    public async Task<IReadOnlyList<Rollenzuweisung>> ZuweisungenAsync(KontoId kontoId, CancellationToken ct) =>
        await db.Zuweisungen.Where(z => z.KontoId == kontoId).ToListAsync(ct);

    public void Hinzufuegen(Benutzerrolle rolle) => db.Rollen.Add(rolle);

    public void Entfernen(Benutzerrolle rolle) => db.Rollen.Remove(rolle);

    public void Hinzufuegen(Rollenzuweisung zuweisung) => db.Zuweisungen.Add(zuweisung);

    public void Entfernen(Rollenzuweisung zuweisung) => db.Zuweisungen.Remove(zuweisung);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
