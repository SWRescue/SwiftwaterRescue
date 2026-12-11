using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application.Systeminfo.Abfragen;

public sealed class SysteminfoAbfrageHandler(IBuildInfo buildInfo, TimeProvider zeit)
    : IHandler<SysteminfoAbfrage, SysteminfoDto>
{
    public const string Anwendungsname = "Swiftwater Rescue";

    /// <summary>Stufe der API; steigt bei Änderungen, die ältere Apps nicht mehr verstehen (VS-08).</summary>
    public const int ApiStufe = 1;

    public Task<Result<SysteminfoDto>> Handle(SysteminfoAbfrage anfrage, CancellationToken ct)
    {
        // VS-03: Produktion zeigt nur die Version; Test und Entwicklung angemeldet auch Abstand, Commit und System.
        var stand = anfrage.Angemeldet && !string.Equals(buildInfo.Umgebung, "Production", StringComparison.OrdinalIgnoreCase)
            ? $"{buildInfo.Build} · {buildInfo.Umgebung}"
            : null;
        var info = new SysteminfoDto(
            Anwendungsname,
            buildInfo.Version,
            buildInfo.Kennung,
            ApiStufe,
            stand,
            zeit.GetUtcNow(),
            [.. Sprache.Alle.Select(s => s.Code)]);
        return Task.FromResult(Result.Erfolg(info));
    }
}
