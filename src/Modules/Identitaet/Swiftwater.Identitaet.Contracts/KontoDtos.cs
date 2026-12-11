namespace Swiftwater.Identitaet.Contracts;

/// <summary>Art des Geräts einer Anmeldung: Browser verfallen nach 90, Apps nach 180 Tagen ohne Verwendung (KO-13).</summary>
public enum GeraeteartDto
{
    Browser = 1,
    App = 2,
}

/// <summary>Anmeldung mit Anmeldename oder E-Mail und Passwort (KO-01).</summary>
/// <param name="Anmeldename">Anmeldename oder E-Mail-Adresse.</param>
/// <param name="Passwort">Passwort.</param>
/// <param name="Geraeteart">Browser oder App; je Gerät eine eigene Sitzung (KO-08).</param>
/// <param name="Geraet">Bezeichnung des Geräts, z. B. «iPhone von Anna» (optional).</param>
/// <param name="AppVersion">Version der App (optional).</param>
public sealed record AnmeldenAnfrage(string Anmeldename, string Passwort, GeraeteartDto Geraeteart, string? Geraet, string? AppVersion);

/// <summary>Zweiter Schritt der Anmeldung mit Code der Authenticator-App oder Wiederherstellungscode (KO-14).</summary>
/// <param name="Vorgang">Kennung aus dem ersten Schritt; gilt 5 Minuten.</param>
/// <param name="Code">Sechsstelliger Code oder Wiederherstellungscode.</param>
public sealed record ZweiFaktorAnmeldenAnfrage(string Vorgang, string Code);

/// <summary>Neuer Zugriffstoken mit dem Erneuerungstoken der Sitzung.</summary>
/// <param name="Erneuerungstoken">Zuletzt erhaltener Erneuerungstoken; wird dabei ersetzt.</param>
public sealed record ErneuernAnfrage(string Erneuerungstoken);

/// <summary>Token einer Sitzung.</summary>
/// <param name="Zugriffstoken">JWT für den Header <c>Authorization: Bearer</c>, kurzlebig.</param>
/// <param name="ZugriffstokenGueltigBis">Ablauf des Zugriffstokens (UTC).</param>
/// <param name="Erneuerungstoken">Für <c>/api/konto/erneuern</c>; nur einmal verwendbar, sicher aufbewahren.</param>
/// <param name="SitzungId">Kennung der Sitzung (Gerät).</param>
public sealed record TokenDto(string Zugriffstoken, DateTimeOffset ZugriffstokenGueltigBis, string Erneuerungstoken, Guid SitzungId);

/// <summary>Ergebnis des ersten Anmeldeschritts: Token oder Aufforderung zum zweiten Faktor.</summary>
/// <param name="Token">Token, wenn keine Zwei-Faktor-Anmeldung eingerichtet ist.</param>
/// <param name="ZweiFaktorVorgang">Kennung für den zweiten Schritt, wenn ein Code nötig ist.</param>
public sealed record AnmeldungDto(TokenDto? Token, string? ZweiFaktorVorgang);

/// <summary>Das angemeldete Konto mit seinen Organisationen.</summary>
/// <param name="Id">Kennung des Kontos.</param>
/// <param name="Anmeldename">Anmeldename.</param>
/// <param name="Name">Angezeigter Name.</param>
/// <param name="Email">E-Mail-Adresse, falls hinterlegt.</param>
/// <param name="PasswortWechselNoetig">Vor allem anderen muss ein neues Passwort gesetzt werden (KO-03, KO-10).</param>
/// <param name="ZweiFaktorAktiv">Ob die Zwei-Faktor-Anmeldung eingerichtet ist.</param>
/// <param name="IstPlattformAdministrator">Darf Organisationen verwalten.</param>
/// <param name="Organisationen">Aktive Mitgliedschaften und offene Einladungen.</param>
/// <param name="Sprache">Gewählte Sprache (ML-02); leer = automatisch.</param>
/// <param name="Geschwindigkeit">Einheit der Geschwindigkeiten (KO-09): ms, kmh, beide; leer = Vorgabe der Organisation.</param>
/// <param name="Profilbild">Profilbild als Data-URL.</param>
public sealed record IchDto(
    Guid Id,
    string Anmeldename,
    string Name,
    string? Email,
    bool PasswortWechselNoetig,
    bool ZweiFaktorAktiv,
    bool IstPlattformAdministrator,
    IReadOnlyList<MeineOrganisationDto> Organisationen,
    string? Sprache,
    string? Geschwindigkeit,
    string? Profilbild);

/// <summary>Persönliche Angaben und Einstellungen ändern (KO-04).</summary>
/// <param name="Name">Angezeigter Name.</param>
/// <param name="Email">E-Mail-Adresse (optional).</param>
/// <param name="Sprache">de, en, fr, it; leer = automatisch (ML-02).</param>
/// <param name="Geschwindigkeit">ms, kmh, beide; leer = Vorgabe der Organisation (KO-09).</param>
public sealed record ProfilAnfrage(string Name, string? Email, string? Sprache, string? Geschwindigkeit);

/// <summary>Profilbild setzen oder entfernen (KO-11).</summary>
/// <param name="Bild">PNG, JPEG, WebP oder GIF als Data-URL, höchstens 100 000 Zeichen; leer = entfernen.</param>
public sealed record ProfilbildAnfrage(string? Bild);

/// <summary>Angemeldetes Gerät (KO-08).</summary>
/// <param name="Id">Kennung der Sitzung.</param>
/// <param name="Art">Browser oder App.</param>
/// <param name="Geraet">Bezeichnung des Geräts.</param>
/// <param name="AppVersion">Version der App.</param>
/// <param name="ErstelltAm">Anmeldung.</param>
/// <param name="ZuletztVerwendetAm">Zuletzt verwendet.</param>
/// <param name="Aktuell">Die Sitzung dieser Anfrage.</param>
public sealed record SitzungDto(Guid Id, GeraeteartDto Art, string? Geraet, string? AppVersion, DateTimeOffset ErstelltAm, DateTimeOffset ZuletztVerwendetAm, bool Aktuell);

/// <summary>Eine Organisation des angemeldeten Kontos.</summary>
/// <param name="Id">Kennung des Mandanten (für Abwesenheiten in ausgewählten Organisationen).</param>
/// <param name="Kennung">Kennung in Adressen.</param>
/// <param name="Name">Name der Organisation.</param>
/// <param name="Eingeladen">Einladung, die noch angenommen werden muss.</param>
/// <param name="ZweiFaktorNoetig">Die Organisation verlangt die Zwei-Faktor-Anmeldung, sie ist aber nicht eingerichtet.</param>
public sealed record MeineOrganisationDto(Guid Id, string Kennung, string Name, bool Eingeladen, bool ZweiFaktorNoetig);

/// <summary>Rechte des angemeldeten Kontos in einer Organisation; die Oberfläche blendet danach aus (BE-08).</summary>
/// <param name="Kennung">Kennung der Organisation.</param>
/// <param name="Name">Name der Organisation.</param>
/// <param name="IstSystemadministrator">Hat alle Rechte.</param>
/// <param name="Rechte">Wirksame Rechte.</param>
public sealed record MeineRechteDto(string Kennung, string Name, bool IstSystemadministrator, IReadOnlyList<string> Rechte);

/// <summary>Ein angemeldetes Gerät mit der gemeldeten Version (VS-07).</summary>
/// <param name="Name">Name der Person.</param>
/// <param name="Art">Browser oder App.</param>
/// <param name="Geraet">Bezeichnung des Geräts.</param>
/// <param name="AppVersion">Gemeldete Version der App; bei Browsern leer.</param>
/// <param name="ZuletztVerwendetAm">Letzte Verwendung.</param>
public sealed record GeraeteversionDto(string Name, GeraeteartDto Art, string? Geraet, string? AppVersion, DateTimeOffset ZuletztVerwendetAm);
