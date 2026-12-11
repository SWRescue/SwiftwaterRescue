using Microsoft.EntityFrameworkCore;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Domain.Applog;
using Swiftwater.Organisation.Domain.Ausbildung;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.Organisation.Domain.Gruppen;
using Swiftwater.Organisation.Domain.Verfuegbarkeit;
using Swiftwater.Organisation.Infrastructure.Persistenz.Applog;
using Swiftwater.Organisation.Infrastructure.Persistenz.Organisation;
using Swiftwater.Organisation.Infrastructure.Persistenz.Verfuegbarkeit;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Infrastructure.Persistenz;

internal sealed class OrganisationSpeicher(OrganisationDbContext db) : IOrganisationSpeicher
{
    public async Task<IReadOnlyList<Einsatzgruppe>> GruppenAsync(CancellationToken ct) =>
        await db.Gruppen.OrderBy(g => g.Name).ToListAsync(ct);

    public Task<Einsatzgruppe?> GruppeAsync(Guid id, CancellationToken ct) => db.Gruppen.FirstOrDefaultAsync(g => g.Id == id, ct);

    public void Hinzufuegen(Einsatzgruppe gruppe) => db.Gruppen.Add(gruppe);

    public void Entfernen(Einsatzgruppe gruppe) => db.Gruppen.Remove(gruppe);

    public async Task<IReadOnlyList<Faehigkeit>> FaehigkeitenAsync(CancellationToken ct) => await db.Faehigkeiten.ToListAsync(ct);

    public Task<Faehigkeit?> FaehigkeitAsync(Guid id, CancellationToken ct) => db.Faehigkeiten.FirstOrDefaultAsync(f => f.Id == id, ct);

    public void Hinzufuegen(Faehigkeit faehigkeit) => db.Faehigkeiten.Add(faehigkeit);

    public void Entfernen(Faehigkeit faehigkeit) => db.Faehigkeiten.Remove(faehigkeit);

    public async Task<IReadOnlyList<Ausbildungseintrag>> AusbildungenAsync(Guid? kontoId, CancellationToken ct) =>
        kontoId is { } k ? await db.Ausbildungen.Where(e => e.KontoId == k).ToListAsync(ct) : await db.Ausbildungen.ToListAsync(ct);

    public Task<Ausbildungseintrag?> AusbildungAsync(Guid id, CancellationToken ct) => db.Ausbildungen.FirstOrDefaultAsync(e => e.Id == id, ct);

    public void Hinzufuegen(Ausbildungseintrag eintrag) => db.Ausbildungen.Add(eintrag);

    public void Entfernen(Ausbildungseintrag eintrag) => db.Ausbildungen.Remove(eintrag);

    public async Task<Organisationseinstellungen> EinstellungenAsync(CancellationToken ct)
    {
        if (await db.Einstellungen.FirstOrDefaultAsync(ct) is { } vorhanden)
        {
            return vorhanden;
        }

        var neu = Organisationseinstellungen.Standard();
        db.Einstellungen.Add(neu);
        return neu;
    }

    public async Task<IReadOnlyList<Datenschutzauszug>> DatenschutzverlaufAsync(CancellationToken ct) =>
        await db.Datenschutzauszuege.AsNoTracking().OrderByDescending(a => a.Zeit).Take(Datenschutzauszug.VerlaufMax).ToListAsync(ct);

    public Task<bool> EinsatzsicherungVorhandenAsync(Guid einsatzId, CancellationToken ct) =>
        db.Einsatzsicherungen.AnyAsync(s => s.EinsatzId == einsatzId, ct);

    public Task<Einsatzsicherung?> EinsatzsicherungAsync(Guid einsatzId, CancellationToken ct) =>
        db.Einsatzsicherungen.AsNoTracking().FirstOrDefaultAsync(s => s.EinsatzId == einsatzId, ct);

    public void Hinzufuegen(Einsatzsicherung sicherung) => db.Einsatzsicherungen.Add(sicherung);

    public async Task DatenschutzauszugHinzufuegenAsync(Datenschutzauszug eintrag, CancellationToken ct)
    {
        var alt = await db.Datenschutzauszuege.OrderByDescending(a => a.Zeit).Skip(Datenschutzauszug.VerlaufMax - 1).ToListAsync(ct);
        db.Datenschutzauszuege.RemoveRange(alt);
        db.Datenschutzauszuege.Add(eintrag);
    }

    public async Task<RechtlicheAngaben> RechtlichesAsync(CancellationToken ct)
    {
        if (await db.Rechtliches.FirstOrDefaultAsync(ct) is { } vorhanden)
        {
            return vorhanden;
        }

        var neu = RechtlicheAngaben.Standard();
        db.Rechtliches.Add(neu);
        return neu;
    }

    public async Task SpeichernAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (NeueEinzelzeilen().Any())
        {
            // Einstellungen gleichzeitig angelegt (eindeutiger Index): die anderen übernehmen und erneut speichern
            foreach (var neu in NeueEinzelzeilen().ToList())
            {
                neu.State = EntityState.Detached;
            }

            await db.SaveChangesAsync(ct);
        }
    }

    private IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry> NeueEinzelzeilen() =>
        db.ChangeTracker.Entries().Where(e => e.State == EntityState.Added && e.Entity is Organisationseinstellungen or RechtlicheAngaben);
}

internal sealed class VerfuegbarkeitSpeicher(VerfuegbarkeitDbContext db) : IVerfuegbarkeitSpeicher
{
    public async Task<IReadOnlyList<Abwesenheit>> AbwesenheitenAsync(IReadOnlyCollection<Guid>? konten, DateTimeOffset ab, CancellationToken ct)
    {
        var abfrage = db.Abwesenheiten.Where(a => a.Bis == null || a.Bis > ab);
        if (konten is not null)
        {
            abfrage = abfrage.Where(a => konten.Contains(a.KontoId));
        }

        return await abfrage.ToListAsync(ct);
    }

    public Task<Abwesenheit?> AbwesenheitAsync(Guid id, CancellationToken ct) => db.Abwesenheiten.FirstOrDefaultAsync(a => a.Id == id, ct);

    public void Hinzufuegen(Abwesenheit abwesenheit) => db.Abwesenheiten.Add(abwesenheit);

    public void Entfernen(Abwesenheit abwesenheit) => db.Abwesenheiten.Remove(abwesenheit);

    public async Task<IReadOnlyList<Einsatzzeitregel>> RegelnAsync(IReadOnlyCollection<Guid>? konten, CancellationToken ct) =>
        konten is null ? await db.Regeln.ToListAsync(ct) : await db.Regeln.Where(r => konten.Contains(r.KontoId)).ToListAsync(ct);

    public Task<Einsatzzeitregel?> RegelAsync(Guid id, CancellationToken ct) => db.Regeln.FirstOrDefaultAsync(r => r.Id == id, ct);

    public void Hinzufuegen(Einsatzzeitregel regel) => db.Regeln.Add(regel);

    public void Entfernen(Einsatzzeitregel regel) => db.Regeln.Remove(regel);

    public async Task KontoEntfernenAsync(Guid kontoId, CancellationToken ct)
    {
        await db.Abwesenheiten.Where(a => a.KontoId == kontoId).ExecuteDeleteAsync(ct);
        await db.Regeln.Where(r => r.KontoId == kontoId).ExecuteDeleteAsync(ct);
    }

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

internal sealed class ApplogSpeicher(ApplogDbContext db) : IApplogSpeicher
{
    public async Task<IReadOnlyList<Logeintrag>> SeiteAsync(long? vor, int anzahl, Logstufe? stufe, string? suche, CancellationToken ct)
    {
        var abfrage = db.Eintraege.AsNoTracking();
        if (vor is { } v)
        {
            abfrage = abfrage.Where(e => e.Id < v);
        }

        if (stufe is { } s)
        {
            abfrage = abfrage.Where(e => e.Stufe == s);
        }

        if (suche is not null)
        {
            abfrage = abfrage.Where(e => e.Text.Contains(suche) || e.Bereich.Contains(suche));
        }

        return await abfrage.OrderByDescending(e => e.Id).Take(anzahl).ToListAsync(ct);
    }
}
