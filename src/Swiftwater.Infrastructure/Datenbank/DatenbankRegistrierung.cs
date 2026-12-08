using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.Datenbank;

/// <summary>Registriert die DbContexts der Module und merkt sie für die Migrationen beim Start vor.</summary>
public static class DatenbankRegistrierung
{
    /// <summary>
    /// DbContext für Daten, die keinem Mandanten gehören (Katalog, Konten): immer in der gemeinsamen Datenbank.
    /// </summary>
    public static IServiceCollection AddSystemDbContext<TContext>(this IServiceCollection services)
        where TContext : ModulDbContext
    {
        services.AddDbContext<TContext>((sp, optionen) =>
            SqlServer(optionen, Verbindung(sp.GetRequiredService<IConfiguration>(), Verbindungen.System)));
        services.AddSingleton(new Migrationsziel(typeof(TContext), Mandantenbezogen: false));
        return services;
    }

    /// <summary>
    /// DbContext für Daten eines Mandanten: Verbindung je nach Mandant (gemeinsame oder eigene Datenbank).
    /// </summary>
    public static IServiceCollection AddMandantDbContext<TContext>(this IServiceCollection services)
        where TContext : MandantDbContext
    {
        services.AddDbContext<TContext>((sp, optionen) =>
        {
            var kontext = sp.GetRequiredService<IMandantKontext>();
            SqlServer(optionen, Verbindung(sp.GetRequiredService<IConfiguration>(), kontext.Verbindungsname));
        });
        services.AddSingleton(new Migrationsziel(typeof(TContext), Mandantenbezogen: true));
        services.AddScoped<IDatenexport, ModulDatenexport<TContext>>();
        return services;
    }

    internal static DbContextOptionsBuilder SqlServer(DbContextOptionsBuilder optionen, string verbindung) =>
        optionen.UseSqlServer(verbindung, sql => sql.EnableRetryOnFailure());

    /// <summary>Liest eine Verbindung aus <c>ConnectionStrings</c>; fehlt sie, mit klarer Meldung statt Nullverweis.</summary>
    public static string Verbindung(IConfiguration konfiguration, string name) =>
        konfiguration.GetConnectionString(name) is { Length: > 0 } wert
            ? wert
            : throw new InvalidOperationException(
                $"Verbindung «ConnectionStrings:{name}» fehlt in der Konfiguration (appsettings, Umgebungsvariable ConnectionStrings__{name}).");
}

/// <summary>Ein DbContext, dessen Migrationen beim Start angewendet werden.</summary>
public sealed record Migrationsziel(Type Context, bool Mandantenbezogen);

/// <summary>Liefert die Verbindungen der Mandanten mit eigener Datenbank; umgesetzt vom Modul Plattform (Katalog).</summary>
public interface IEigeneDatenbanken
{
    Task<IReadOnlyCollection<string>> VerbindungsnamenAsync(CancellationToken ct);
}
