namespace Swiftwater.Plattform.Contracts;

/// <summary>Öffentliche Angaben eines Mandanten, z. B. für die Anmeldeseite; ohne Anmeldung abrufbar.</summary>
/// <param name="Kennung">Kennung in Adressen (<c>/api/t/{kennung}</c>).</param>
/// <param name="Name">Name der Organisation.</param>
public sealed record MandantInfoDto(string Kennung, string Name);

/// <summary>Mandant im Katalog, für die Verwaltung der Plattform.</summary>
/// <param name="Id">Kennung des Mandanten in der Datenbank.</param>
/// <param name="Kennung">Kennung in Adressen.</param>
/// <param name="Name">Name der Organisation.</param>
/// <param name="Aktiv">Ob der Mandant aktiv ist; gesperrte Mandanten sind für niemanden erreichbar.</param>
/// <param name="EigeneDatenbank">Ob die Daten in einer eigenen Datenbank liegen.</param>
/// <param name="ErstelltAm">Zeitpunkt der Erfassung (UTC).</param>
public sealed record MandantDto(Guid Id, string Kennung, string Name, bool Aktiv, bool EigeneDatenbank, DateTimeOffset ErstelltAm);
