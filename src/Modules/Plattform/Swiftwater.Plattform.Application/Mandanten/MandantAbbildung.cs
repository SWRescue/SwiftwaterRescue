using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain.Mandanten;

namespace Swiftwater.Plattform.Application.Mandanten;

internal static class MandantAbbildung
{
    public static MandantDto AlsDto(this Mandant mandant) => new(
        mandant.Id.Wert,
        mandant.Kennung.Wert,
        mandant.Name,
        mandant.IstAktiv,
        mandant.EigeneVerbindung is not null,
        mandant.ErstelltAm);
}
