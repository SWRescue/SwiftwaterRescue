using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Organisation;

/// <summary>Passwortregeln und Zwei-Faktor-Pflicht der Organisation (KO-10, KO-14).</summary>
public sealed record RichtlinieAbfrage;

public sealed class RichtlinieAbfrageHandler(IKatalogSpeicher katalog, IMandantKontext mandant) : IHandler<RichtlinieAbfrage, RichtlinieDto>
{
    public async Task<Result<RichtlinieDto>> Handle(RichtlinieAbfrage anfrage, CancellationToken ct) =>
        (await katalog.RichtlinieAsync(mandant.MandantId, ct) ?? MandantRichtlinie.Standard(mandant.MandantId)).AlsDto();
}

public sealed record RichtlinieSpeichernBefehl(KontoId Akteur, RichtlinieDto Daten);

public sealed class RichtlinieSpeichernHandler(IKatalogSpeicher katalog, IMandantKontext mandant) : IHandler<RichtlinieSpeichernBefehl, RichtlinieDto>
{
    public async Task<Result<RichtlinieDto>> Handle(RichtlinieSpeichernBefehl anfrage, CancellationToken ct)
    {
        var richtlinie = await katalog.RichtlinieAsync(mandant.MandantId, ct);
        if (richtlinie is null)
        {
            richtlinie = MandantRichtlinie.Standard(mandant.MandantId);
            katalog.Hinzufuegen(richtlinie);
        }

        var d = anfrage.Daten;

        // Wer die Pflicht einschaltet, sperrte sich ohne eigene Zwei-Faktor-Anmeldung sonst selbst aus.
        if (d.ZweiFaktorVerlangt && !richtlinie.ZweiFaktorVerlangt && await katalog.KontoAsync(anfrage.Akteur, ct) is { ZweiFaktorAktiv: false })
        {
            return Fehler.Validierung("richtlinie.zwei_faktor_selbst_noetig", "Bitte zuerst für das eigene Konto die Zwei-Faktor-Anmeldung einrichten.");
        }

        richtlinie.RegelnSetzen(new Passwortregeln(d.MinLaenge, d.Zeichenarten, d.NichtBenutzername, d.KeinHaeufiges, d.BeiAnmeldungPruefen, d.VerboteneBegriffe ?? []));
        richtlinie.ZweiFaktorVerlangen(d.ZweiFaktorVerlangt);
        await katalog.SpeichernAsync(ct);
        return richtlinie.AlsDto();
    }
}

internal static class RichtlinieAbbildung
{
    public static RichtlinieDto AlsDto(this MandantRichtlinie r) =>
        new(r.MinLaenge, r.Zeichenarten, r.NichtBenutzername, r.KeinHaeufiges, r.BeiAnmeldungPruefen, r.VerboteneBegriffe, r.ZweiFaktorVerlangt);
}
