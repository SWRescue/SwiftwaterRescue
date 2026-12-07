using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Application.Mandanten.Anlegen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Infrastructure.Mandanten;

/// <summary>Ein Mandant aus der Konfiguration (<c>Plattform:StartMandanten</c>).</summary>
public sealed class StartMandant
{
    public string Kennung { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// Legt beim Start die Mandanten aus <c>Plattform:StartMandanten</c> an, wenn es sie noch nicht gibt.
/// Für die Ersteinrichtung (IIS, Testsystem) und das lokale Entwickeln; bestehende bleiben unverändert.
/// </summary>
internal sealed partial class StartMandanten(
    IServiceProvider dienste,
    IConfiguration konfiguration,
    ILogger<StartMandanten> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var mandanten = konfiguration.GetSection("Plattform:StartMandanten").Get<List<StartMandant>>() ?? [];
        if (mandanten.Count == 0)
        {
            return;
        }

        using var scope = dienste.CreateScope();
        var speicher = scope.ServiceProvider.GetRequiredService<IMandantenSpeicher>();
        var anlegen = scope.ServiceProvider.GetRequiredService<IHandler<MandantAnlegenBefehl, MandantDto>>();

        foreach (var eintrag in mandanten)
        {
            var kennung = MandantKennung.Lesen(eintrag.Kennung);
            if (kennung.IstErfolg && await speicher.KennungVergebenAsync(kennung.Wert, cancellationToken))
            {
                continue;
            }

            var ergebnis = await anlegen.Handle(new MandantAnlegenBefehl(eintrag.Kennung, eintrag.Name), cancellationToken);
            if (ergebnis.IstErfolg)
            {
                LogAngelegt(logger, ergebnis.Wert.Kennung);
            }
            else
            {
                LogFehler(logger, eintrag.Kennung, ergebnis.Fehler.Beschreibung);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Start-Mandant {Kennung} angelegt")]
    private static partial void LogAngelegt(ILogger logger, string kennung);

    [LoggerMessage(Level = LogLevel.Error, Message = "Start-Mandant {Kennung} nicht angelegt: {Grund}")]
    private static partial void LogFehler(ILogger logger, string kennung, string grund);
}
