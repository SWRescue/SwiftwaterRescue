using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Plattform.Application.Mandanten.Abfragen;
using Swiftwater.Plattform.Application.Mandanten.Anlegen;
using Swiftwater.Plattform.Application.Mandanten.Verwalten;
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
        services.AddScoped<IHandler<MandantAnlegenBefehl, MandantDto>, MandantAnlegenHandler>();
        services.AddScoped<IHandler<MandantInfoAbfrage, MandantInfoDto>, MandantInfoAbfrageHandler>();
        services.AddScoped<IHandler<MandantenAbfrage, IReadOnlyList<MandantDto>>, MandantenAbfrageHandler>();
        services.AddScoped<IHandler<MandantAendernBefehl, MandantDto>, MandantAendernHandler>();
        services.AddScoped<IFaelligkeit, Systeminfo.Versionswechsel>();
        return services;
    }
}
