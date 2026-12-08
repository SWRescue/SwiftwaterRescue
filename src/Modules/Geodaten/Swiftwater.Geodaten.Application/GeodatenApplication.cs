using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Application;

public static class GeodatenApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddGeodatenApplication(this IServiceCollection services)
    {
        services.AddScoped<GewaessernetzDienst>();
        services.AddScoped<ObjektDienst>();
        services.AddScoped<IDatenquellen, GeodatenDatenquellen>();
        services.AddScoped<IGeodaten>(sp => sp.GetRequiredService<ObjektDienst>());
        services.AddScoped<IHandler<GewaessernetzAbfrage, GewaessernetzDto>, GewaessernetzAbfrageHandler>();
        services.AddScoped<IHandler<GewaessernetzMeldenBefehl, Erledigt>, GewaessernetzMeldenHandler>();
        services.AddScoped<IHandler<GeraeteergebnisseBefehl, Erledigt>, GeraeteergebnisseHandler>();
        services.AddScoped<IHandler<ObjektkachelAbfrage, ObjektkachelDto>, ObjektkachelAbfrageHandler>();
        services.AddScoped<IHandler<ObjektartenAbfrage, IReadOnlyList<ObjektartDto>>, ObjektartenAbfrageHandler>();
        services.AddScoped<QuellenHandler>();
        services.AddScoped<IHandler<QuellenAbfrage, GeodatenQuellenDto>>(sp => sp.GetRequiredService<QuellenHandler>());
        services.AddScoped<IHandler<QuellenAendernBefehl, GeodatenQuellenDto>>(sp => sp.GetRequiredService<QuellenHandler>());
        services.AddScoped<IHandler<StatistikAbfrage, QuellenstatistikDto>>(sp => sp.GetRequiredService<QuellenHandler>());
        services.AddScoped<IHandler<StatistikZuruecksetzenBefehl, Erledigt>>(sp => sp.GetRequiredService<QuellenHandler>());
        services.AddScoped<IHandler<QuellentestBefehl, QuellentestDto>>(sp => sp.GetRequiredService<QuellenHandler>());
        return services;
    }
}
