using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Dokumente.Application;
using Swiftwater.Dokumente.Infrastructure.Dienste;
using Swiftwater.Dokumente.Infrastructure.Persistenz;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Dokumente.Infrastructure;

public static class DokumenteModul
{
    /// <summary>Registriert das Modul Dokumente: Ablage und Fotos.</summary>
    public static IServiceCollection AddDokumenteModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        _ = konfiguration;
        services.AddDokumenteApplication();
        services.AddScoped<Swiftwater.SharedKernel.IEinsatzAnonymisierung, FotoAnonymisierung>();
        services.AddMandantDbContext<DokumenteDbContext>();
        services.AddScoped<IDokumenteSpeicher, DokumenteSpeicher>();
        services.AddSingleton<ITextauszug, Textauszug>();
        return services;
    }
}
