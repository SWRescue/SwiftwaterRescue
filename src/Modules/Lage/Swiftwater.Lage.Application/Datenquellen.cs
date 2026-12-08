using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

/// <summary>Eingeschaltete Kartenanbieter für die Seite «Lizenzen» (RC-03); die eigene Karte nur, wenn eingerichtet.</summary>
internal sealed class LageDatenquellen(ILageSpeicher speicher, IEigeneKarte eigeneKarte) : IDatenquellen
{
    public async Task<IReadOnlyList<Datenquelle>> QuellenAsync(CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        return
        [
            .. Kataloge.Kartenanbieter
                .Where(k => e.Karten.Contains(k.Schluessel) && (k.Schluessel != Kataloge.EigeneKarte || eigeneKarte.Url is not null))
                .Select(k => new Datenquelle("karte", k.Name, k.Quellenangabe, k.Bedingungen, k.Lizenz)),
        ];
    }
}
