using Microsoft.EntityFrameworkCore;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog;

namespace Swiftwater.Identitaet.Infrastructure.Anmeldung;

/// <summary>Eine Abfrage je Anfrage: Sitzung offen und nicht verfallen, Konto aktiv.</summary>
internal sealed class Sitzungspruefung(IdentitaetDbContext db, TimeProvider zeit) : ISitzungspruefung
{
    public async Task<AngemeldetesKonto?> PruefenAsync(Guid kontoId, Guid sitzungId, CancellationToken ct)
    {
        var id = new KontoId(kontoId);
        var treffer = await db.Sitzungen.AsNoTracking()
            .Where(s => s.Id == sitzungId && s.KontoId == id && s.BeendetAm == null)
            .Join(db.Konten.Where(k => k.Aktiv), s => s.KontoId, k => k.Id, (s, k) => new { Sitzung = s, k.PasswortWechselNoetig, k.IstPlattformAdministrator })
            .FirstOrDefaultAsync(ct);
        return treffer is null || treffer.Sitzung.IstVerfallen(zeit.GetUtcNow())
            ? null
            : new AngemeldetesKonto(kontoId, sitzungId, treffer.PasswortWechselNoetig, treffer.IstPlattformAdministrator);
    }
}
