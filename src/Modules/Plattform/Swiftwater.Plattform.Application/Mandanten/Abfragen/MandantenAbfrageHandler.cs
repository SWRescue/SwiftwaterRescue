using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application.Mandanten.Abfragen;

public sealed class MandantenAbfrageHandler(IMandantenSpeicher speicher) : IHandler<MandantenAbfrage, IReadOnlyList<MandantDto>>
{
    public async Task<Result<IReadOnlyList<MandantDto>>> Handle(MandantenAbfrage anfrage, CancellationToken ct) =>
        Result.Erfolg<IReadOnlyList<MandantDto>>([.. (await speicher.AlleAsync(ct)).Select(m => m.AlsDto())]);
}
