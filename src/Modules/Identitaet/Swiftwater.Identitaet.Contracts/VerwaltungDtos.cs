namespace Swiftwater.Identitaet.Contracts;

/// <summary>Benutzerrolle einer Organisation (BE-01).</summary>
/// <param name="Id">Kennung der Rolle.</param>
/// <param name="Name">Name.</param>
/// <param name="Rechte">Rechte; beim Systemadministrator alle.</param>
/// <param name="IstSystemadministrator">Feste Rolle mit allen Rechten (BE-03).</param>
/// <param name="Vorausgewaehlt">Bei neuen Benutzern vorausgewählt (BE-05).</param>
/// <param name="AnzahlMitglieder">So viele Personen haben die Rolle.</param>
/// <param name="AlleGruppenAufbieten">Darf alle Einsatzgruppen und «Alle aufbietbaren Personen» aufbieten (EI-15).</param>
/// <param name="AufbietbareGruppen">Einsatzgruppen, die die Rolle aufbieten darf (EI-15).</param>
public sealed record RolleDto(
    Guid Id,
    string Name,
    IReadOnlyList<string> Rechte,
    bool IstSystemadministrator,
    bool Vorausgewaehlt,
    int AnzahlMitglieder,
    bool AlleGruppenAufbieten,
    IReadOnlyList<Guid> AufbietbareGruppen);

/// <summary>Rolle anlegen oder ändern.</summary>
/// <param name="Name">Name.</param>
/// <param name="Rechte">Rechte.</param>
/// <param name="Vorausgewaehlt">Bei neuen Benutzern vorausgewählt (BE-05).</param>
/// <param name="AlleGruppenAufbieten">Darf alle Einsatzgruppen aufbieten (EI-15).</param>
/// <param name="AufbietbareGruppen">Sonst diese Einsatzgruppen.</param>
public sealed record RolleSpeichernAnfrage(
    string Name,
    IReadOnlyList<string> Rechte,
    bool Vorausgewaehlt,
    bool AlleGruppenAufbieten = false,
    IReadOnlyList<Guid>? AufbietbareGruppen = null);

/// <summary>Person einer Organisation.</summary>
/// <param name="KontoId">Kennung des Kontos.</param>
/// <param name="Anmeldename">Anmeldename.</param>
/// <param name="Name">Name.</param>
/// <param name="Email">E-Mail-Adresse.</param>
/// <param name="Eingeladen">Bestehendes Konto, das die Einladung noch nicht angenommen hat.</param>
/// <param name="Rollen">Kennungen der Benutzerrollen.</param>
/// <param name="PasswortWechselNoetig">Muss beim nächsten Anmelden ein eigenes Passwort setzen.</param>
/// <param name="ZweiFaktorAktiv">Zwei-Faktor-Anmeldung eingerichtet.</param>
/// <param name="LetzteAnmeldungAm">Letzte Anmeldung (UTC).</param>
/// <param name="Deaktiviert">Deaktiviert (BE-06): kein Zugriff, Daten bleiben, reaktivierbar.</param>
/// <param name="Profilbild">Profilbild als Data-URL (BE-09).</param>
/// <param name="Telefon">Telefonnummer für den Direktanruf (EK-10).</param>
public sealed record MitgliedDto(
    Guid KontoId,
    string Anmeldename,
    string Name,
    string? Email,
    bool Eingeladen,
    IReadOnlyList<Guid> Rollen,
    bool PasswortWechselNoetig,
    bool ZweiFaktorAktiv,
    DateTimeOffset? LetzteAnmeldungAm,
    bool Deaktiviert,
    string? Profilbild,
    string? Telefon = null);

/// <summary>Ergebnis des Entfernens einer Person (BE-07).</summary>
/// <param name="KontoGeloescht">Das Konto gehörte zu keiner weiteren Organisation und wurde ganz gelöscht.</param>
public sealed record MitgliedEntferntDto(bool KontoGeloescht);

/// <summary>
/// Person aufnehmen: Gibt es den Anmeldenamen schon, wird das Konto eingeladen (es muss annehmen);
/// sonst entsteht ein neues Konto mit dem vorläufigen Passwort.
/// </summary>
/// <param name="Anmeldename">Anmeldename (neu oder bestehend).</param>
/// <param name="Name">Name (nur bei neuem Konto).</param>
/// <param name="Email">E-Mail (nur bei neuem Konto, optional).</param>
/// <param name="Passwort">Vorläufiges Passwort (nur bei neuem Konto).</param>
/// <param name="Rollen">Benutzerrollen; leer = die vorausgewählten.</param>
public sealed record MitgliedAufnehmenAnfrage(string Anmeldename, string? Name, string? Email, string? Passwort, IReadOnlyList<Guid>? Rollen);

/// <summary>Benutzerrollen einer Person setzen.</summary>
public sealed record RollenZuweisenAnfrage(IReadOnlyList<Guid> Rollen);

/// <summary>Erste Person mit der Rolle Systemadministrator einer Organisation (Plattform-Administration).</summary>
/// <param name="Anmeldename">Anmeldename (neu oder bestehend; ein bestehendes Konto wird direkt Mitglied).</param>
/// <param name="Name">Name (nur bei neuem Konto).</param>
/// <param name="Email">E-Mail (nur bei neuem Konto, optional).</param>
/// <param name="Passwort">Vorläufiges Passwort (nur bei neuem Konto).</param>
public sealed record SystemadministratorAnfrage(string Anmeldename, string? Name, string? Email, string? Passwort);
