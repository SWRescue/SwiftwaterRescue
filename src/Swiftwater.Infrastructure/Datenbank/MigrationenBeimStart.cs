using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.Datenbank;

/// <summary>
/// Wendet beim Start die EF-Migrationen aller Module an: Systemdaten in der gemeinsamen Datenbank,
/// Mandantendaten in der gemeinsamen und in jeder eigenen Datenbank (ADR 0004). Abschaltbar mit
/// <c>Datenbank:MigrationenBeimStart = false</c>, wenn das Deployment die Migrationen ausführt.
/// </summary>
internal sealed partial class MigrationenBeimStart(
    IServiceProvider dienste,
    IConfiguration konfiguration,
    IEnumerable<Migrationsziel> ziele,
    ILogger<MigrationenBeimStart> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!konfiguration.GetValue("Datenbank:MigrationenBeimStart", true))
        {
            return;
        }

        var alle = ziele.ToList();

        // Zuerst die Systemdaten: Der Katalog muss stehen, bevor die eigenen Datenbanken bekannt sind.
        foreach (var ziel in alle.Where(z => !z.Mandantenbezogen))
        {
            await MigrierenAsync(ziel.Context, Verbindungen.System, cancellationToken);
        }

        var verbindungen = new List<string> { Verbindungen.System };
        using (var scope = dienste.CreateScope())
        {
            if (scope.ServiceProvider.GetService<IEigeneDatenbanken>() is { } eigene)
            {
                verbindungen.AddRange(await eigene.VerbindungsnamenAsync(cancellationToken));
            }
        }

        foreach (var ziel in alle.Where(z => z.Mandantenbezogen))
        {
            foreach (var verbindung in verbindungen.Distinct(StringComparer.Ordinal))
            {
                await MigrierenAsync(ziel.Context, verbindung, cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task MigrierenAsync(Type contextTyp, string verbindungsname, CancellationToken ct)
    {
        var optionen = (DbContextOptionsBuilder)Activator.CreateInstance(typeof(DbContextOptionsBuilder<>).MakeGenericType(contextTyp))!;
        DatenbankRegistrierung.SqlServer(optionen, DatenbankRegistrierung.Verbindung(konfiguration, verbindungsname));

        using var scope = dienste.CreateScope();
        var argumente = typeof(MandantDbContext).IsAssignableFrom(contextTyp)
            ? new object[] { optionen.Options, new OhneMandant() }
            : [optionen.Options];
        await using var context = (DbContext)ActivatorUtilities.CreateInstance(scope.ServiceProvider, contextTyp, argumente);

        var offen = (await context.Database.GetPendingMigrationsAsync(ct)).ToList();
        if (offen.Count > 0)
        {
            LogMigration(logger, contextTyp.Name, verbindungsname, offen.Count);
            await context.Database.MigrateAsync(ct);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrationen {Context} in Verbindung {Verbindung}: {Anzahl} offen, werden angewendet")]
    private static partial void LogMigration(ILogger logger, string context, string verbindung, int anzahl);

    /// <summary>Migrationen lesen keine Daten; ein Zugriff auf den Mandanten wäre ein Fehler.</summary>
    private sealed class OhneMandant : IMandantKontext
    {
        public bool IstGesetzt => false;

        public MandantId MandantId => throw new InvalidOperationException("Migrationen haben keinen Mandanten.");

        public string Verbindungsname => throw new InvalidOperationException("Migrationen haben keinen Mandanten.");
    }
}
