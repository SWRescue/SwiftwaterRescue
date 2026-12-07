using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Swiftwater.Einsatzkonfiguration.Application;
using Swiftwater.Einsatzkonfiguration.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Infrastructure.Persistenz;

internal sealed class KonfigurationSpeicher(KonfigurationDbContext db) : IKonfigurationSpeicher
{
    public async Task<Einsatzeinstellungen> EinstellungenAsync(CancellationToken ct)
    {
        if (await db.Einstellungen.FirstOrDefaultAsync(ct) is { } vorhanden)
        {
            return vorhanden;
        }

        // Erster Zugriff der Organisation: Startwerte sofort speichern, damit die folgenden Abfragen sie sehen.
        var neu = Einsatzeinstellungen.Standard();
        db.Einstellungen.Add(neu);
        db.Einsatztypen.AddRange(Startwerte.Einsatztypen());
        db.Einrueckoptionen.AddRange(Startwerte.Einrueckoptionen());
        db.Spezialrollen.AddRange(Startwerte.Spezialrollen());
        try
        {
            await db.SaveChangesAsync(ct);
            return neu;
        }
        catch (DbUpdateException)
        {
            // Gleichzeitig angelegt (eindeutiger Index): die Startwerte der anderen Anfrage gelten.
            foreach (var eintrag in db.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
            {
                eintrag.State = EntityState.Detached;
            }

            return await db.Einstellungen.FirstAsync(ct);
        }
    }

    public async Task<IReadOnlyList<Einsatztyp>> EinsatztypenAsync(CancellationToken ct) =>
        await db.Einsatztypen.OrderBy(t => t.Reihenfolge).ThenBy(t => t.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<Einrueckoption>> EinrueckoptionenAsync(CancellationToken ct) =>
        await db.Einrueckoptionen.OrderBy(o => o.Kategorie).ThenBy(o => o.Reihenfolge).ToListAsync(ct);

    public async Task<IReadOnlyList<Spezialrolle>> SpezialrollenAsync(CancellationToken ct) =>
        await db.Spezialrollen.OrderBy(r => r.Kategorie).ThenBy(r => r.Reihenfolge).ToListAsync(ct);

    public async Task<IReadOnlyList<VorlageExterne>> VorlagenAsync(CancellationToken ct) => await db.Vorlagen.ToListAsync(ct);

    public void Hinzufuegen(Einsatztyp typ) => db.Einsatztypen.Add(typ);

    public void Hinzufuegen(Einrueckoption option) => db.Einrueckoptionen.Add(option);

    public void Hinzufuegen(Spezialrolle rolle) => db.Spezialrollen.Add(rolle);

    public void Hinzufuegen(VorlageExterne vorlage) => db.Vorlagen.Add(vorlage);

    public void Entfernen(VorlageExterne vorlage) => db.Vorlagen.Remove(vorlage);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Nur für «dotnet ef migrations add»: Die Verbindung wird dabei nicht geöffnet.</summary>
internal sealed class KonfigurationDbContextEntwurf : IDesignTimeDbContextFactory<KonfigurationDbContext>
{
    public KonfigurationDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<KonfigurationDbContext>().UseSqlServer("Server=entwurf").Options, new OhneMandant());

    private sealed class OhneMandant : IMandantKontext
    {
        public bool IstGesetzt => false;

        public MandantId MandantId => throw new InvalidOperationException("Entwurf ohne Mandant.");

        public string Verbindungsname => Verbindungen.System;
    }
}
