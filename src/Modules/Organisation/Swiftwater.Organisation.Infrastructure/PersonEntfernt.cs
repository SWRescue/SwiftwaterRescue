using Microsoft.EntityFrameworkCore;
using Swiftwater.Organisation.Infrastructure.Persistenz.Organisation;
using Swiftwater.Organisation.Infrastructure.Persistenz.Verfuegbarkeit;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Infrastructure;

/// <summary>
/// Eine Person wurde aus der Organisation gelöscht (BE-07, BE-13): aus den Einsatzgruppen austragen, ihre
/// Ausbildungen löschen, Abwesenheiten und Regeln nur für diese Organisation löschen bzw. aus der Auswahl
/// nehmen. Wurde das Konto ganz gelöscht, gehen alle Abwesenheiten und Regeln.
/// </summary>
internal sealed class PersonEntfernt(OrganisationDbContext db, VerfuegbarkeitDbContext verfuegbarkeit, IMandantKontext mandant) : IPersonEntfernt
{
    public async Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct)
    {
        foreach (var gruppe in (await db.Gruppen.ToListAsync(ct)).Where(g => g.Mitglieder.Contains(kontoId)))
        {
            gruppe.MitgliedEntfernen(kontoId);
        }

        db.Ausbildungen.RemoveRange(await db.Ausbildungen.Where(e => e.KontoId == kontoId).ToListAsync(ct));
        await db.SaveChangesAsync(ct);

        var abwesenheiten = await verfuegbarkeit.Abwesenheiten.Where(a => a.KontoId == kontoId).ToListAsync(ct);
        var regeln = await verfuegbarkeit.Regeln.Where(r => r.KontoId == kontoId).ToListAsync(ct);
        foreach (var a in abwesenheiten)
        {
            if (kontoGeloescht || a.NurIn(mandant.MandantId))
            {
                verfuegbarkeit.Abwesenheiten.Remove(a);
            }
            else if (a.Mandanten.Contains(mandant.MandantId.Wert))
            {
                a.Aendern(a.Art, a.Von, a.Bis, a.Bemerkung, a.Mandanten.Where(m => m != mandant.MandantId.Wert).ToList());
            }
        }

        foreach (var r in regeln)
        {
            if (kontoGeloescht || r.NurIn(mandant.MandantId))
            {
                verfuegbarkeit.Regeln.Remove(r);
            }
            else if (r.Mandanten.Contains(mandant.MandantId.Wert))
            {
                r.Aendern(r.Art, r.Tage, r.Von, r.Bis, r.Bemerkung, r.Mandanten.Where(m => m != mandant.MandantId.Wert).ToList());
            }
        }

        await verfuegbarkeit.SaveChangesAsync(ct);
    }
}
