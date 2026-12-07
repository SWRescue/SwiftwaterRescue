using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application.Mandanten.Verwalten;

public sealed class MandantAendernHandler(IMandantenSpeicher speicher, IMandantKatalog katalog) : IHandler<MandantAendernBefehl, MandantDto>
{
    public async Task<Result<MandantDto>> Handle(MandantAendernBefehl anfrage, CancellationToken ct)
    {
        var kennung = MandantKennung.Lesen(anfrage.Kennung);
        var mandant = kennung.IstErfolg ? await speicher.NachKennungAsync(kennung.Wert, ct) : null;
        if (mandant is null)
        {
            return Fehler.NichtGefunden("mandant.nicht_gefunden", "Diese Organisation gibt es nicht.");
        }

        var umbenannt = mandant.Umbenennen(anfrage.Name);
        if (!umbenannt.IstErfolg)
        {
            return umbenannt.Fehler;
        }

        if (anfrage.Aktiv)
        {
            mandant.Entsperren();
        }
        else
        {
            mandant.Sperren();
        }

        await speicher.SpeichernAsync(ct);

        // Sperren wirkt sofort, nicht erst nach Ablauf des Zwischenspeichers.
        katalog.Vergessen(new MandantEintrag(mandant.Id, mandant.Kennung.Wert, mandant.Name, mandant.IstAktiv, mandant.Verbindungsname));
        return mandant.AlsDto();
    }
}
