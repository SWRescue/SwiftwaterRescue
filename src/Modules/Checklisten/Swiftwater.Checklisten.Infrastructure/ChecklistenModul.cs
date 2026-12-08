using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Checklisten.Application;
using Swiftwater.Checklisten.Infrastructure.Persistenz;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Checklisten.Infrastructure;

public static class ChecklistenModul
{
    /// <summary>Registriert das Modul Checklisten: Vorlagen, ausgefüllte Listen und Mängel.</summary>
    public static IServiceCollection AddChecklistenModul(this IServiceCollection services)
    {
        services.AddChecklistenApplication();
        services.AddScoped<Swiftwater.SharedKernel.IEinsatzAnonymisierung, ChecklistenAnonymisierung>();
        services.AddMandantDbContext<ChecklistenDbContext>();
        services.AddScoped<IChecklistenSpeicher, ChecklistenSpeicher>();
        return services;
    }
}
