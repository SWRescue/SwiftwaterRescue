using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Umwelt.Application;

namespace Swiftwater.Umwelt.Infrastructure;

/// <summary>
/// Führt die Kennlinien nachts nach (PA-09): zwischen 1 und 5 Uhr (Schweizer Zeit) alle 15 Minuten je aktivem Mandanten
/// höchstens drei veraltete, nicht übersteuerte Kennlinien.
/// </summary>
internal sealed partial class KennlinienNacht(IServiceScopeFactory scopes, TimeProvider zeit, ILogger<KennlinienNacht> log) : BackgroundService
{
    private static readonly TimeSpan Takt = TimeSpan.FromMinutes(15);

    /// <summary>Nur in der Nacht (1 bis 5 Uhr Schweizer Zeit).</summary>
    internal static bool Nacht(DateTimeOffset jetzt)
    {
        var lokal = TimeZoneInfo.ConvertTime(jetzt, Zone()).Hour;
        return lokal is >= 1 and <= 5;
    }

    private static TimeZoneInfo Zone() =>
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Zurich", out var z) ? z : TimeZoneInfo.Utc;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var takt = new PeriodicTimer(Takt, zeit);
            while (await takt.WaitForNextTickAsync(stoppingToken))
            {
                if (Nacht(zeit.GetUtcNow()))
                {
                    await DurchlaufAsync(stoppingToken);
                }
            }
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
                await scope.ServiceProvider.GetRequiredService<IHandler<KennlinienNachfuehrenBefehl, int>>().Handle(new KennlinienNachfuehrenBefehl(), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFehler(log, m.Kennung, ex.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kennlinien im Mandanten {Kennung} nicht nachgeführt ({Art})")]
    private static partial void LogFehler(ILogger logger, string kennung, string art);
}
