using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.Foederation.Application;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Infrastructure;

/// <summary>
/// Stiller Test der Partnerorganisationen (ER-10): schaut jede Stunde je aktivem Mandanten nach, ob der tägliche Test fällig ist,
/// und prüft dann alle aktiven Partner. Ergebnis und Ampel stehen in der Verwaltung der Partner.
/// </summary>
internal sealed partial class StillerPartnertest(IServiceScopeFactory scopes, TimeProvider zeit, ILogger<StillerPartnertest> log) : BackgroundService
{
    private static readonly TimeSpan Start = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Takt = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(Start, zeit, stoppingToken);
            using var takt = new PeriodicTimer(Takt, zeit);
            do
            {
                await DurchlaufAsync(stoppingToken);
            }
            while (await takt.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Beenden der Anwendung
        }
    }

    private async Task DurchlaufAsync(CancellationToken ct)
    {
        IReadOnlyList<MandantEintrag> mandanten;
        using (var scope = scopes.CreateScope())
        {
            mandanten = await scope.ServiceProvider.GetRequiredService<IMandantKatalog>().AktiveAsync(ct);
        }

        foreach (var m in mandanten)
        {
            try
            {
                using var scope = scopes.CreateScope();
                scope.ServiceProvider.GetRequiredService<IMandantKontextSetzen>().Setzen(m.Id, m.Verbindungsname);
                await scope.ServiceProvider.GetRequiredService<IHandler<StillerTestBefehl, FoederationVerwaltungDto>>().Handle(new StillerTestBefehl(null), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFehler(log, m.Kennung, ex.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stiller Test der Partner im Mandanten {Kennung} fehlgeschlagen ({Art})")]
    private static partial void LogFehler(ILogger logger, string kennung, string art);
}
