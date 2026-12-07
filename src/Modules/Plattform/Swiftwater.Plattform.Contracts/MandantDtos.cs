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

/// <summary>Neue Organisation (Plattform-Administration).</summary>
/// <param name="Kennung">Kennung in Adressen, z. B. «sgb»; danach nicht mehr änderbar.</param>
/// <param name="Name">Name der Organisation.</param>
public sealed record MandantAnlegenAnfrage(string Kennung, string Name);

/// <summary>Name und Status einer Organisation ändern (Plattform-Administration).</summary>
/// <param name="Name">Neuer Name.</param>
/// <param name="Aktiv">false = gesperrt: Die Organisation ist für niemanden mehr erreichbar.</param>
public sealed record MandantAendernAnfrage(string Name, bool Aktiv);
