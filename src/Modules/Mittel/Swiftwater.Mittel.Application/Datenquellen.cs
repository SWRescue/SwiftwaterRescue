using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Application;

/// <summary>ADS-B-Quellen der Helikopter, wenn die Funktion eingeschaltet ist (RC-03).</summary>
internal sealed class MittelDatenquellen(IMittelSpeicher speicher) : IDatenquellen
{
    public async Task<IReadOnlyList<Datenquelle>> QuellenAsync(CancellationToken ct) =>
        (await speicher.EinstellungenAsync(ct)).An
            ?
            [
                new("helikopter", "adsb.fi", "adsb.fi", "https://adsb.fi", "nicht kommerziell, gemäss Bedingungen von adsb.fi"),
                new("helikopter", "adsb.lol", "adsb.lol", "https://adsb.lol", "ODbL 1.0"),
            ]
            : [];
}
