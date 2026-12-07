namespace Swiftwater.Plattform.Application.Mandanten.Anlegen;

/// <summary>Legt einen neuen Mandanten in der gemeinsamen Datenbank an.</summary>
/// <param name="Kennung">Kennung in Adressen, z. B. «sg-bern».</param>
/// <param name="Name">Name der Organisation.</param>
public sealed record MandantAnlegenBefehl(string Kennung, string Name);
