using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Sitzungen;

namespace Swiftwater.Identitaet.Application.Abstraktionen;

public enum PasswortPruefung
{
    Falsch,
    Richtig,

    /// <summary>Richtig, aber mit älterem Verfahren gehasht: neu hashen und speichern.</summary>
    RichtigNeuHashen,
}

/// <summary>Hash von Passwörtern (ASP.NET Core Identity, PBKDF2).</summary>
public interface IPasswortHasher
{
    string Hashen(string passwort);

    PasswortPruefung Pruefen(string hash, string passwort);
}

/// <summary>Stellt kurzlebige Zugriffstoken (JWT) aus.</summary>
public interface IZugriffstokenDienst
{
    (string Token, DateTimeOffset GueltigBis) Ausstellen(KontoId kontoId, Guid sitzungId);
}

/// <summary>Erster Anmeldeschritt war erfolgreich, der zweite Faktor fehlt noch.</summary>
public sealed record Anmeldevorgang(KontoId KontoId, Geraeteart Art, string? Geraet, string? AppVersion);

/// <summary>Kurzlebige Anmeldevorgänge zwischen Passwort und Code (5 Minuten).</summary>
public interface IAnmeldevorgaenge
{
    string Beginnen(Anmeldevorgang vorgang);

    Anmeldevorgang? Lesen(string kennung);

    void Beenden(string kennung);
}

/// <summary>KO-12: Bremse je IP-Adresse (30 Fehlversuche innert 15 Minuten).</summary>
public interface IAnmeldebremse
{
    bool IstGesperrt(string? ip);

    void Fehlversuch(string? ip);
}

/// <summary>Einstellungen des Moduls aus der Konfiguration.</summary>
public interface IIdentitaetEinstellungen
{
    /// <summary>Adresse der Weboberfläche für Links in E-Mails; ohne Angabe gibt es keine E-Mail «Passwort vergessen».</summary>
    Uri? WebAdresse { get; }

    /// <summary>Name in der Authenticator-App und in E-Mails.</summary>
    string Plattformname { get; }
}
