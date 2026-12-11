namespace Swiftwater.Organisation.Contracts;

/// <summary>Einsatzgruppe (EI-13).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="FarbeBeimNamen">Farbpunkt beim Namen der Mitglieder in der Verwaltung (EI-24).</param>
/// <param name="Aktiv">Aktiv oder deaktiviert.</param>
/// <param name="Mitglieder">Konten der Mitglieder.</param>
public sealed record GruppeDto(Guid Id, string Name, string Farbe, bool FarbeBeimNamen, bool Aktiv, IReadOnlyList<Guid> Mitglieder);

/// <summary>Einsatzgruppe anlegen oder ändern.</summary>
/// <param name="Name">Name, höchstens 100 Zeichen.</param>
/// <param name="Farbe">Farbe als #rrggbb; leer = eine noch nicht verwendete Farbe.</param>
/// <param name="FarbeBeimNamen">Farbpunkt beim Namen (Standard an).</param>
/// <param name="Aktiv">Aktiv (beim Anlegen immer).</param>
/// <param name="Mitglieder">Konten der Mitglieder; nur Personen der Organisation.</param>
public sealed record GruppeSpeichernAnfrage(string Name, string? Farbe, bool FarbeBeimNamen, bool Aktiv, IReadOnlyList<Guid> Mitglieder);
