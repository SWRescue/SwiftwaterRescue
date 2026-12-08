using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Organisation.Application;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Infrastructure.Persistenz;
using Swiftwater.Organisation.Infrastructure.Persistenz.Applog;
using Swiftwater.Organisation.Infrastructure.Persistenz.Organisation;
using Swiftwater.Organisation.Infrastructure.Persistenz.Verfuegbarkeit;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Infrastructure;

public static class OrganisationModul
{
    /// <summary>Registriert das Modul Organisation: Einsatzgruppen, Verfügbarkeit, Ausbildung, Einstellungen, Applikationslog.</summary>
    public static IServiceCollection AddOrganisationModul(this IServiceCollection services)
    {
        services.AddOrganisationApplication();

        services.AddMandantDbContext<OrganisationDbContext>();
        services.AddMandantDbContext<ApplogDbContext>();
        services.AddSystemDbContext<VerfuegbarkeitDbContext>();
        services.AddScoped<IOrganisationSpeicher, OrganisationSpeicher>();
        services.AddScoped<IVerfuegbarkeitSpeicher, VerfuegbarkeitSpeicher>();
        services.AddScoped<IApplogSpeicher, ApplogSpeicher>();
        services.AddScoped<IApplikationslog, Applikationslog>();
        services.AddSingleton<IAuszugPdf, AuszugPdf>();
        services.AddScoped<IPersonEntfernt, PersonEntfernt>();
        return services;
    }
}
