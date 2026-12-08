using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Konzepte.Application;
using Swiftwater.Konzepte.Infrastructure.Persistenz;

namespace Swiftwater.Konzepte.Infrastructure;

public static class KonzepteModul
{
    /// <summary>Registriert das Modul Konzepte: Einsatzkonzepte, Laden im Einsatz und Verhalten je Einsatztyp.</summary>
    public static IServiceCollection AddKonzepteModul(this IServiceCollection services)
    {
        services.AddKonzepteApplication();
        services.AddMandantDbContext<KonzepteDbContext>();
        services.AddScoped<IKonzepteSpeicher, KonzepteSpeicher>();
        return services;
    }
}
