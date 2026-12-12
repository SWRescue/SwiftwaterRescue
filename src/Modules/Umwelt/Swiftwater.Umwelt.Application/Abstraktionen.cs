using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Application;

/// <summary>Speicher des Moduls Umwelt im Mandanten der Anfrage.</summary>
public interface IUmweltSpeicher
{
    /// <summary>Einstellungen des Mandanten, beim ersten Zugriff mit Standardwerten angelegt.</summary>
    Task<Umwelteinstellungen> EinstellungenAsync(CancellationToken ct);

    /// <summary>Persönliche Stationen; mit <paramref name="erstellen"/> wird ein fehlender Eintrag angelegt.</summary>
    Task<PersoenlicheStationen?> MeineAsync(Guid kontoId, bool erstellen, CancellationToken ct);

    Task<IReadOnlyList<Einsatzmessung>> MessungenAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(Einsatzmessung messung);

    Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Einstellungen «Unwetterwarnungen», beim ersten Zugriff mit Standardwerten angelegt.</summary>
    Task<Unwettereinstellungen> UnwettereinstellungenAsync(CancellationToken ct);

    Task<IReadOnlyList<Unwettermeldung>> UnwettermeldungenAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(Unwettermeldung meldung);

    /// <summary>Überwachung von Pegel und Abfluss des Einsatzes, leer = noch keine.</summary>
    Task<Pegelueberwachung?> PegelueberwachungAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(Pegelueberwachung ueberwachung);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Messdaten aller Stationen aus den Quellen, gemeinsam für alle Mandanten zwischengespeichert (PA-03).</summary>
public interface IMessdatenQuelle
{
    /// <summary>Aktueller Stand; ruft die Quellen ab, wenn der Zwischenspeicher abgelaufen ist.</summary>
    Task<Messdaten> AktuellAsync(CancellationToken ct);

    /// <summary>Stand je Quelle für die Verwaltung (PA-08).</summary>
    IReadOnlyList<QuellenstandDto> Stand();
}

/// <summary>Unwetterwarnungen von MeteoSchweiz, gemeinsam für alle Mandanten zwischengespeichert (UW-03).</summary>
public interface IUnwetterQuelle
{
    /// <summary>Aktueller Stand; ruft die Quelle ab, wenn der Zwischenspeicher abgelaufen ist oder <paramref name="frisch"/> verlangt wird.</summary>
    Task<Unwetterdaten> AktuellAsync(bool frisch, CancellationToken ct);

    /// <summary>Letzter Versuch: Zeit, Dauer und Art des Fehlers.</summary>
    (DateTimeOffset? Versucht, int Millisekunden, string? Fehler) Versuch();
}

public static class UmweltApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddUmweltApplication(this IServiceCollection services)
    {
        Handler<Messstationen>(services);
        Handler<Unwetterwarnungen>(services);
        services.AddScoped<ITeilnahmeBeendet, UmweltEinsatzEnde>();
        services.AddScoped<IWassertemperatur, Wassertemperatur>();
        services.AddScoped<IDatenquellen, UmweltDatenquellen>();
        services.AddScoped<IPersonEntfernt, UmweltPersonEntfernt>();
        return services;
    }

    private static void Handler<T>(IServiceCollection services)
        where T : class
    {
        services.AddScoped<T>();
        foreach (var schnittstelle in typeof(T).GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IHandler<,>)))
        {
            services.AddScoped(schnittstelle, sp => sp.GetRequiredService<T>());
        }
    }
}
