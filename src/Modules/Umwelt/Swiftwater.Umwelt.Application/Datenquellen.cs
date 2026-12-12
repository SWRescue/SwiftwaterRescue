using Swiftwater.SharedKernel;

namespace Swiftwater.Umwelt.Application;

/// <summary>Hydrologische Daten des BAFU und Unwetterwarnungen von MeteoSchweiz (RC-03).</summary>
internal sealed class UmweltDatenquellen : IDatenquellen
{
    public Task<IReadOnlyList<Datenquelle>> QuellenAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Datenquelle>>(
        [
            new("hydro", "Hydrologische Daten", "Bundesamt für Umwelt BAFU", "https://www.hydrodaten.admin.ch", "Open Government Data, mit Quellenangabe"),
            new("hydro", "existenz.ch API", "BAFU über existenz.ch", "https://api.existenz.ch", "Open Government Data, mit Quellenangabe"),
            new("hydro", "Datenplattform (Flussvermessung, Stundenwerte) und Abflussvorhersage", "Bundesamt für Umwelt BAFU", "https://data.bafu.admin.ch", "Open Government Data, mit Quellenangabe"),
            new("unwetter", "Unwetterwarnungen über MeteoAlarm", "MeteoSchweiz", "https://meteoalarm.org/en/live/page/redistribution-of-data", "CC BY 4.0"),
        ]);
}
