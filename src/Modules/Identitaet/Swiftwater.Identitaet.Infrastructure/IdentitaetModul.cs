using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Identitaet.Application;
using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Infrastructure.Anmeldung;
using Swiftwater.Identitaet.Infrastructure.Persistenz;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Organisation;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Infrastructure;

public static class IdentitaetModul
{
    /// <summary>Registriert das Modul Identität: Konten, Sitzungen, Mitgliedschaften, Rollen und Rechte.</summary>
    public static IServiceCollection AddIdentitaetModul(this IServiceCollection services)
    {
        services.AddIdentitaetApplication();

        services.AddSystemDbContext<IdentitaetDbContext>();
        services.AddMandantDbContext<RollenDbContext>();
        services.AddScoped<IKatalogSpeicher, KatalogSpeicher>();
        services.AddScoped<IRollenSpeicher, RollenSpeicher>();
        services.AddScoped<ISitzungspruefung, Sitzungspruefung>();
        services.AddScoped<IDatenexport, KontenDatenexport>();

        services.AddSingleton<IPasswortHasher, PasswortHasher>();
        services.AddSingleton<ZugriffstokenEinstellungen>();
        services.AddSingleton<IZugriffstokenDienst, ZugriffstokenDienst>();
        services.AddSingleton<IAnmeldevorgaenge, Anmeldevorgaenge>();
        services.AddSingleton<IAnmeldebremse, Anmeldebremse>();
        services.AddSingleton<IIdentitaetEinstellungen, IdentitaetEinstellungen>();

        // Nach den Start-Mandanten (Modul Plattform vorher registrieren)
        services.AddHostedService<StartKonten>();
        return services;
    }
}
