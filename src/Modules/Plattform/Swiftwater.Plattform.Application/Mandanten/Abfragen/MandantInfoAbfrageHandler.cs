using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application.Mandanten.Abfragen;

public sealed class MandantInfoAbfrageHandler(IMandantenSpeicher speicher)
    : IHandler<MandantInfoAbfrage, MandantInfoDto>
{
    public static readonly Fehler NichtGefunden =
        Fehler.NichtGefunden("mandant.nicht_gefunden", "Diese Organisation gibt es nicht.");

    public async Task<Result<MandantInfoDto>> Handle(MandantInfoAbfrage anfrage, CancellationToken ct)
    {
        // Ungültige Kennung, unbekannter und gesperrter Mandant sehen von aussen gleich aus.
        var kennung = MandantKennung.Lesen(anfrage.Kennung);
        if (!kennung.IstErfolg)
        {
            return NichtGefunden;
        }

        var mandant = await speicher.NachKennungAsync(kennung.Wert, ct);
        return mandant is { IstAktiv: true }
            ? new MandantInfoDto(mandant.Kennung.Wert, mandant.Name)
            : NichtGefunden;
    }
}
