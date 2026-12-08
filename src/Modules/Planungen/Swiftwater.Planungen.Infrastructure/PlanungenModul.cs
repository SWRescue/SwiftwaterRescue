using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Planungen.Application;
using Swiftwater.Planungen.Infrastructure.Persistenz;

namespace Swiftwater.Planungen.Infrastructure;

public static class PlanungenModul
{
    /// <summary>Registriert das Modul Planungen: vorbereitete Übungen, Übungsplan und Anmeldung.</summary>
    public static IServiceCollection AddPlanungenModul(this IServiceCollection services)
    {
        services.AddPlanungenApplication();
        services.AddMandantDbContext<PlanungenDbContext>();
        services.AddScoped<IPlanungenSpeicher, PlanungenSpeicher>();
        return services;
    }
}
