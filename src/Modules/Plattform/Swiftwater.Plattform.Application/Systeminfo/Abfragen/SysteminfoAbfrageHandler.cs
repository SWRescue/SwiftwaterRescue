using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application.Systeminfo.Abfragen;

public sealed class SysteminfoAbfrageHandler(IBuildInfo buildInfo, TimeProvider zeit)
    : IHandler<SysteminfoAbfrage, SysteminfoDto>
{
    public const string Anwendungsname = "Swiftwater Rescue";

    public Task<Result<SysteminfoDto>> Handle(SysteminfoAbfrage anfrage, CancellationToken ct)
    {
        var info = new SysteminfoDto(
            Anwendungsname,
            buildInfo.Version,
            buildInfo.Umgebung,
            zeit.GetUtcNow(),
            [.. Sprache.Alle.Select(s => s.Code)]);
        return Task.FromResult(Result.Erfolg(info));
    }
}
