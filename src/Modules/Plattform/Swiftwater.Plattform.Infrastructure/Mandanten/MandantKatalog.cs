using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.Plattform.Infrastructure.Persistenz;

namespace Swiftwater.Plattform.Infrastructure.Mandanten;

/// <summary>
/// Katalog für die Auflösung je Anfrage, mit kurzem Zwischenspeicher: Gefundene Mandanten eine Minute,
/// unbekannte Kennungen 10 Sekunden (bremst das Durchprobieren von Kennungen, ohne neue Mandanten lange zu verstecken).
/// </summary>
internal sealed class MandantKatalog(PlattformDbContext db, IMemoryCache cache) : IMandantKatalog, IEigeneDatenbanken
{
    private static readonly TimeSpan Gefunden = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Unbekannt = TimeSpan.FromSeconds(10);

    public async Task<MandantEintrag?> NachKennungAsync(string kennung, CancellationToken ct)
    {
        var gelesen = MandantKennung.Lesen(kennung);
        if (!gelesen.IstErfolg)
        {
            return null;
        }

        var schluessel = $"mandant:{gelesen.Wert.Wert}";
        if (cache.TryGetValue(schluessel, out MandantEintrag? eintrag))
        {
            return eintrag;
        }

        var mandant = await db.Mandanten.AsNoTracking().SingleOrDefaultAsync(m => m.Kennung == gelesen.Wert, ct);
        eintrag = mandant is null
            ? null
            : new MandantEintrag(mandant.Id, mandant.Kennung.Wert, mandant.Name, mandant.IstAktiv, mandant.Verbindungsname);
        cache.Set(schluessel, eintrag, eintrag is null ? Unbekannt : Gefunden);
        return eintrag;
    }

    public async Task<IReadOnlyCollection<string>> VerbindungsnamenAsync(CancellationToken ct) =>
        await db.Mandanten.AsNoTracking()
            .Where(m => m.EigeneVerbindung != null)
            .Select(m => m.EigeneVerbindung!)
            .Distinct()
            .ToListAsync(ct);
}
