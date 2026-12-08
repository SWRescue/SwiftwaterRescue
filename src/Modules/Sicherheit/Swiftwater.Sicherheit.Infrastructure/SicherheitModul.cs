using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Sicherheit.Application;
using Swiftwater.Sicherheit.Infrastructure.Persistenz;

namespace Swiftwater.Sicherheit.Infrastructure;

public static class SicherheitModul
{
    /// <summary>Registriert das Modul Sicherheit: Notruf, Wasserzeit und Totmann.</summary>
    public static IServiceCollection AddSicherheitModul(this IServiceCollection services)
    {
        services.AddSicherheitApplication();
        services.AddScoped<Swiftwater.SharedKernel.IEinsatzAnonymisierung, SicherheitAnonymisierung>();
        services.AddMandantDbContext<SicherheitDbContext>();
        services.AddScoped<ISicherheitsSpeicher, SicherheitSpeicher>();
        return services;
    }
}
