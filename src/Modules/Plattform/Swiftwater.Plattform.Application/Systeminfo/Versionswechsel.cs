using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application.Systeminfo;

/// <summary>
/// Schreibt einen Wechsel der Version ins Applikationslog der Organisation («Version a → b», VS-09). Läuft mit den
/// Fälligkeiten des Mandanten, also beim ersten Aufruf nach einem Deployment.
/// </summary>
internal sealed class Versionswechsel(
    IBuildInfo buildInfo,
    IMandantKontext kontext,
    IMandantenSpeicher speicher,
    IApplikationslog log) : IFaelligkeit
{
    public async Task AusfuehrenAsync(DateTimeOffset jetzt, CancellationToken ct)
    {
        if (!kontext.IstGesetzt)
        {
            return;
        }

        var mandant = await speicher.NachIdAsync(kontext.MandantId, ct);
        if (mandant is null)
        {
            return;
        }

        var erstmals = mandant.LetzteVersion is null;
        var bisher = mandant.VersionMerken(buildInfo.Build);
        if (bisher is null && !erstmals)
        {
            return;
        }

        await speicher.SpeichernAsync(ct);
        if (bisher is not null)
        {
            await log.SchreibenAsync(Logstufe.Info, "system", $"Version {bisher} → {buildInfo.Build}", null, ct);
        }
    }
}
