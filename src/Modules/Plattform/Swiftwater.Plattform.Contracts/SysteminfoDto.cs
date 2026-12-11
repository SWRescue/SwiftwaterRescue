namespace Swiftwater.Plattform.Contracts;

/// <summary>Angaben zum laufenden System, ohne Anmeldung abrufbar (heute Route <c>version</c>).</summary>
/// <param name="Name">Name der Anwendung.</param>
/// <param name="Version">Release-Version MAJOR.MINOR.PATCH (VS-01, VS-04).</param>
/// <param name="Kennung">Kennung der Auslieferung; ändert sie sich, ist eine neue Fassung verfügbar (VS-06, VS-11).</param>
/// <param name="ApiStufe">Stufe der API; ist sie höher als die der App, soll die App aktualisiert werden (VS-08).</param>
/// <param name="Stand">
/// Nur angemeldet und ausserhalb der Produktion: Abstand zum Release, Commit und System, z. B. «0.1.0+12.abc1234 · Test» (VS-03).
/// </param>
/// <param name="Serverzeit">Aktuelle Zeit des Servers in UTC.</param>
/// <param name="Sprachen">Unterstützte Sprachen der Oberfläche, die erste ist die Standardsprache.</param>
public sealed record SysteminfoDto(
    string Name,
    string Version,
    string Kennung,
    int ApiStufe,
    string? Stand,
    DateTimeOffset Serverzeit,
    IReadOnlyList<string> Sprachen);
