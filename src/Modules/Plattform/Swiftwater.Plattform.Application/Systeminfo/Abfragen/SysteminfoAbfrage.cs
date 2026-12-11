namespace Swiftwater.Plattform.Application.Systeminfo.Abfragen;

/// <summary>Fragt die Angaben zum laufenden System ab; angemeldet mit dem Stand des Builds (VS-03).</summary>
public sealed record SysteminfoAbfrage(bool Angemeldet = false);
