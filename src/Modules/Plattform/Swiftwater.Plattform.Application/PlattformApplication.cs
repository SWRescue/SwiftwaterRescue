using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Plattform.Application.Systeminfo.Abfragen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application;

public static class PlattformApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddPlattformApplication(this IServiceCollection services)
    {
        services.AddScoped<IHandler<SysteminfoAbfrage, SysteminfoDto>, SysteminfoAbfrageHandler>();
        return services;
    }
}
