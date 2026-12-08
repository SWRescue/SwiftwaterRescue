using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Lage.Application;
using Swiftwater.Lage.Infrastructure.Persistenz;

namespace Swiftwater.Lage.Infrastructure;

public static class LageModul
{
    /// <summary>Registriert das Modul Lage: Lage im Einsatz, feste Standorte und Einstellungen.</summary>
    public static IServiceCollection AddLageModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddLageApplication();
        services.AddScoped<Swiftwater.SharedKernel.IEinsatzAnonymisierung, LageAnonymisierung>();
        services.AddMandantDbContext<LageDbContext>();
        services.AddScoped<ILageSpeicher, LageSpeicher>();
        services.AddSingleton<IEigeneKarte>(new EigeneKarte(konfiguration["Lage:EigeneKarte"]));
        return services;
    }
}

/// <summary>
/// Eigene Vektorkarte (KA-14) aus «Lage:EigeneKarte»: eine https-Adresse oder ein Pfad auf dem eigenen Server
/// (z. B. /karten/osm.pmtiles); alles andere gilt als nicht eingerichtet.
/// </summary>
internal sealed class EigeneKarte(string? wert) : IEigeneKarte
{
    public string? Url { get; } = Pruefen(wert);

    internal static string? Pruefen(string? wert)
    {
        wert = wert?.Trim();
        if (string.IsNullOrEmpty(wert))
        {
            return null;
        }

        if (wert.StartsWith('/') && !wert.StartsWith("//", StringComparison.Ordinal))
        {
            return wert;
        }

        return Uri.TryCreate(wert, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.ToString() : null;
    }
}
