using Microsoft.EntityFrameworkCore;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>
/// Prüft den globalen Mandantenfilter von <see cref="MandantDbContext"/> gegen SQL Server (ADR 0004):
/// Lesen nur eigener Daten, Schreiben nur mit eigenem Mandanten, ohne Mandanten gar kein Zugriff.
/// </summary>
public sealed class MandantentrennungTests(SqlServerContainer sql) : IAsyncLifetime
{
    private static readonly MandantId MandantA = MandantId.Neu();
    private static readonly MandantId MandantB = MandantId.Neu();

    private readonly string _verbindung = sql.Verbindung("trennung_" + Guid.NewGuid().ToString("N")[..12]);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = Context(null);
        await db.Database.EnsureCreatedAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Neue_Eintraege_erhalten_den_aktuellen_Mandanten()
    {
        await using (var db = Context(MandantA))
        {
            db.Notizen.Add(new Notiz("von A"));
            await db.SaveChangesAsync(Ct);
        }

        await using var pruefen = Context(MandantA);
        var notiz = await pruefen.Notizen.SingleAsync(n => n.Text == "von A", Ct);
        Assert.Equal(MandantA, notiz.TenantId);
    }

    [Fact]
    public async Task Ein_Mandant_sieht_die_Daten_eines_anderen_nicht()
    {
        await using (var db = Context(MandantA))
        {
            db.Notizen.Add(new Notiz("geheim von A"));
            await db.SaveChangesAsync(Ct);
        }

        await using var b = Context(MandantB);
        Assert.False(await b.Notizen.AnyAsync(n => n.Text == "geheim von A", Ct));
        Assert.Null(await b.Notizen.FirstOrDefaultAsync(n => n.TenantId == MandantA, Ct));
    }

    [Fact]
    public async Task Ohne_Mandant_schlaegt_jede_Abfrage_fehl()
    {
        await using var db = Context(null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Notizen.ToListAsync(Ct));
    }

    [Fact]
    public async Task Eintrag_eines_anderen_Mandanten_kann_nicht_geaendert_werden()
    {
        Guid id;
        await using (var a = Context(MandantA))
        {
            var notiz = new Notiz("A");
            a.Notizen.Add(notiz);
            await a.SaveChangesAsync(Ct);
            id = notiz.Id;
        }

        // Der Filter wird hier bewusst umgangen, um einen Fehler im Code nachzustellen.
        await using var b = Context(MandantB);
        var fremd = await b.Notizen.IgnoreQueryFilters().SingleAsync(n => n.Id == id, Ct);
        fremd.Text = "von B überschrieben";

        await Assert.ThrowsAsync<InvalidOperationException>(() => b.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Neuer_Eintrag_mit_fremdem_Mandanten_wird_abgelehnt()
    {
        await using var a = Context(MandantA);
        a.Notizen.Add(new Notiz("untergeschoben") { TenantId = MandantB });

        await Assert.ThrowsAsync<InvalidOperationException>(() => a.SaveChangesAsync(Ct));
    }

    private TestDbContext Context(MandantId? mandant) =>
        new(new DbContextOptionsBuilder<TestDbContext>().UseSqlServer(_verbindung).Options, new FesterMandant(mandant));

    private sealed class Notiz(string text) : Entity<Guid>(Guid.CreateVersion7()), IMandantGebunden
    {
        public string Text { get; set; } = text;

        public MandantId TenantId { get; init; }
    }

    private sealed class TestDbContext(DbContextOptions<TestDbContext> options, IMandantKontext kontext)
        : MandantDbContext(options, kontext)
    {
        public override string Schema => "test";

        public DbSet<Notiz> Notizen => Set<Notiz>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Notiz>().Property(n => n.Id).ValueGeneratedNever();
            base.OnModelCreating(modelBuilder);
        }
    }

    private sealed class FesterMandant(MandantId? mandant) : IMandantKontext
    {
        public bool IstGesetzt => mandant is not null;

        public MandantId MandantId => mandant ?? throw new InvalidOperationException("Kein Mandant gesetzt.");

        public string Verbindungsname => Verbindungen.System;
    }
}
