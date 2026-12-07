namespace Swiftwater.Identitaet.Contracts;

/// <summary>Zwei-Faktor-Anmeldung einrichten: zuerst das Passwort (KO-14).</summary>
public sealed record ZweiFaktorEinrichtenAnfrage(string Passwort);

/// <summary>Schlüssel für die Authenticator-App.</summary>
/// <param name="Schluessel">Schlüssel zum Abtippen (Base32, in Vierergruppen).</param>
/// <param name="Uri">otpauth-Adresse für den QR-Code.</param>
public sealed record ZweiFaktorSchluesselDto(string Schluessel, string Uri);

/// <summary>Erster Code aus der Authenticator-App; schaltet die Zwei-Faktor-Anmeldung ein.</summary>
public sealed record ZweiFaktorBestaetigenAnfrage(string Code);

/// <summary>Ausschalten bzw. neue Wiederherstellungscodes: nur mit Passwort und Code.</summary>
public sealed record ZweiFaktorPruefenAnfrage(string Passwort, string Code);

/// <summary>Zehn einmal gültige Wiederherstellungscodes; werden nur jetzt angezeigt.</summary>
public sealed record WiederherstellungscodesDto(IReadOnlyList<string> Codes);
