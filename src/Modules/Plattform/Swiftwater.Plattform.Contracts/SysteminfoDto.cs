namespace Swiftwater.Plattform.Contracts;

/// <summary>Angaben zum laufenden System, ohne Anmeldung abrufbar (heute Route <c>version</c>).</summary>
/// <param name="Name">Name der Anwendung.</param>
/// <param name="Version">Version der Anwendung (SemVer, ohne Build-Kennung).</param>
/// <param name="Umgebung">Umgebung, z. B. «Development», «Test», «Production».</param>
/// <param name="Serverzeit">Aktuelle Zeit des Servers in UTC.</param>
/// <param name="Sprachen">Unterstützte Sprachen der Oberfläche, die erste ist die Standardsprache.</param>
public sealed record SysteminfoDto(
    string Name,
    string Version,
    string Umgebung,
    DateTimeOffset Serverzeit,
    IReadOnlyList<string> Sprachen);
