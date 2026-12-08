using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Infrastructure.Push;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Infrastructure.Echtzeit;

/// <summary>Meldungen über SignalR an offene Apps und über Firebase an Geräte; Fehler werden nur protokolliert.</summary>
internal sealed partial class Meldungen(
    IHubContext<EinsatzHub> hub,
    IMandantKontext mandant,
    IMandantKatalog katalog,
    PushWarteschlange warteschlange,
    ILogger<Meldungen> log) : IMeldungen
{
    public async Task GeaendertAsync(Guid einsatzId, CancellationToken ct)
    {
        try
        {
            if (await KennungAsync(ct) is { } kennung)
            {
                await hub.Clients.Group(EinsatzHub.MandantGruppe(kennung)).SendAsync("einsatz", einsatzId, ct);
            }
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            LogFehler(log, fehler);
        }
    }

    public async Task SendenAsync(IReadOnlyCollection<Guid> konten, MeldungDto meldung, bool push, CancellationToken ct)
    {
        if (konten.Count == 0)
        {
            return;
        }

        try
        {
            if (await KennungAsync(ct) is not { } kennung)
            {
                return;
            }

            var mitMandant = meldung with { Mandant = kennung };
            await hub.Clients.Groups(konten.Select(k => EinsatzHub.KontoGruppe(kennung, k)).ToList()).SendAsync("meldung", mitMandant, ct);
            if (push)
            {
                warteschlange.Einreihen(new PushAuftrag(konten, mitMandant));
            }
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            LogFehler(log, fehler);
        }
    }

    public async Task StillAsync(IReadOnlyCollection<Guid> konten, MeldungDto meldung, CancellationToken ct)
    {
        if (konten.Count > 0 && await KennungAsync(ct) is { } kennung)
        {
            warteschlange.Einreihen(new PushAuftrag(konten, meldung with { Mandant = kennung }, Still: true));
        }
    }

    private async Task<string?> KennungAsync(CancellationToken ct) =>
        mandant.IstGesetzt ? (await katalog.NachIdAsync(mandant.MandantId, ct))?.Kennung : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Echtzeitmeldung fehlgeschlagen.")]
    private static partial void LogFehler(ILogger logger, Exception fehler);
}
