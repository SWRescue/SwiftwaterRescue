using Microsoft.EntityFrameworkCore;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.Datenbank;

/// <summary>
/// Basis aller DbContexts: ein Schema je Modul (ADR 0003), gemeinsame Konventionen,
/// Zeiten als <c>datetimeoffset</c>.
/// </summary>
public abstract class ModulDbContext(DbContextOptions options) : DbContext(options)
{
    /// <summary>Schema des Moduls in der Datenbank, z. B. «plattform» oder «einsatz».</summary>
    public abstract string Schema { get; }

    /// <summary>Name der Tabelle mit den angewendeten Migrationen; liegt im Schema des Moduls.</summary>
    public const string MigrationsTabelle = "__EFMigrationsHistory";

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        optionsBuilder.UseSqlServer(sql => sql.MigrationsHistoryTable(MigrationsTabelle, Schema));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly, typ => KonfigurationGehoertZu(typ));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        configurationBuilder.Properties<MandantId>().HaveConversion<MandantIdKonverter>();
    }

    /// <summary>
    /// Nur Konfigurationen dieses DbContext anwenden, wenn mehrere in einer Assembly liegen.
    /// Standard: alle Konfigurationen im Namespace des DbContext.
    /// </summary>
    protected virtual bool KonfigurationGehoertZu(Type konfiguration) =>
        konfiguration.Namespace?.StartsWith(GetType().Namespace ?? string.Empty, StringComparison.Ordinal) == true;
}
