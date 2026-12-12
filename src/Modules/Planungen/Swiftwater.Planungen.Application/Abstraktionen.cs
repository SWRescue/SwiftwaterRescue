using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Planungen.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Application;

/// <summary>Planungen und Anmeldungen des Mandanten (Datenbank des Mandanten, Schema «planungen»).</summary>
public interface IPlanungenSpeicher
{
    Task<IReadOnlyList<Planung>> PlanungenAsync(CancellationToken ct);

    Task<Planung?> PlanungAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<Anmeldung>> AnmeldungenAsync(IReadOnlyCollection<Guid> planungIds, CancellationToken ct);

    /// <summary>Alle Anmeldungen einer Person.</summary>
    Task<IReadOnlyList<Anmeldung>> AnmeldungenVonAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Planung, aus der der Einsatz gestartet wurde, oder leer.</summary>
    Task<Planung?> PlanungZuEinsatzAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Übungselemente der Planungen, nach Reihenfolge.</summary>
    Task<IReadOnlyList<Uebungselement>> ElementeAsync(IReadOnlyCollection<Guid> planungIds, CancellationToken ct);

    /// <summary>Speichert eine Freigabe; false, wenn eine andere Anfrage das Element gleichzeitig freigegeben hat.</summary>
    Task<bool> FreigabeSpeichernAsync(CancellationToken ct);

    void Hinzufuegen<T>(T eintrag)
        where T : class;

    void Entfernen<T>(T eintrag)
        where T : class;

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Person aus der Organisation entfernt: Anmeldungen löschen, aus Übungsleitung und Aufgebot nehmen.</summary>
internal sealed class PlanungenPersonEntfernt(IPlanungenSpeicher speicher) : IPersonEntfernt
{
    public async Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct)
    {
        foreach (var a in await speicher.AnmeldungenVonAsync(kontoId, ct))
        {
            speicher.Entfernen(a);
        }

        foreach (var p in (await speicher.PlanungenAsync(ct)).Where(p => p.Uebungsleitung.Contains(kontoId) || p.Personen.Contains(kontoId)))
        {
            p.PersonEntfernen(kontoId);
        }

        await speicher.SpeichernAsync(ct);
    }
}

/// <summary>Person kommt in Übungsdaten vor: Anmeldung zu einer Übung (BE-07); Aufgebot und Übungsleitung sind nur Vorbereitung.</summary>
internal sealed class PlanungenPersonVerwendet(IPlanungenSpeicher speicher) : IPersonVerwendet
{
    public async Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct) =>
        (await speicher.AnmeldungenVonAsync(kontoId, ct)).Count > 0;
}

public static class PlanungenApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddPlanungenApplication(this IServiceCollection services)
    {
        Handler<PlanungenVerwaltung>(services);
        Handler<PlanungenMitglieder>(services);
        Handler<UebungselementeVerwaltung>(services);
        Handler<UebungImEinsatz>(services);
        Handler<Partneruebungen>(services);
        services.AddScoped<Foederation.Contracts.IPartnerroute, PlanungenLeitungRoute>();
        services.AddScoped<IPersonEntfernt, PlanungenPersonEntfernt>();
        services.AddScoped<IPersonVerwendet, PlanungenPersonVerwendet>();
        services.AddScoped<Organisation.Contracts.IKalenderQuelle, PlanungKalenderquelle>();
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
