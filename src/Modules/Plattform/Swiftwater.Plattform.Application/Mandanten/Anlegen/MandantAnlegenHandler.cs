using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application.Mandanten.Anlegen;

public sealed class MandantAnlegenHandler(IMandantenSpeicher speicher, TimeProvider zeit)
    : IHandler<MandantAnlegenBefehl, MandantDto>
{
    public async Task<Result<MandantDto>> Handle(MandantAnlegenBefehl anfrage, CancellationToken ct)
    {
        var angelegt = Mandant.Anlegen(anfrage.Kennung, anfrage.Name, zeit.GetUtcNow());
        if (!angelegt.IstErfolg)
        {
            return angelegt.Fehler;
        }

        var mandant = angelegt.Wert;
        if (await speicher.KennungVergebenAsync(mandant.Kennung, ct))
        {
            return Fehler.Konflikt("mandant.kennung_vergeben", $"Die Kennung «{mandant.Kennung}» ist bereits vergeben.");
        }

        speicher.Hinzufuegen(mandant);
        await speicher.SpeichernAsync(ct);
        return mandant.AlsDto();
    }
}
