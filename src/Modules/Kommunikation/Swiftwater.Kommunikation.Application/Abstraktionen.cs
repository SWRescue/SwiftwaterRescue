using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Application;

/// <summary>Daten der Kommunikation des Mandanten (Datenbank des Mandanten, Schema «kommunikation»).</summary>
public interface IKommunikationSpeicher
{
    /// <summary>Funkeinstellungen; ohne gespeicherte die Standardwerte (zum Speichern hinzugefügt).</summary>
    Task<Funkeinstellungen> FunkeinstellungenAsync(CancellationToken ct);

    Task<IReadOnlyList<Kanal>> KanaeleAsync(CancellationToken ct);

    Task<IReadOnlyList<FunkTyp>> FunkTypenAsync(CancellationToken ct);

    Task<EinsatzFunk?> EinsatzFunkAsync(Guid einsatzId, CancellationToken ct);

    Task<IReadOnlyList<Durchsage>> DurchsagenAsync(Guid einsatzId, CancellationToken ct);

    Task<Durchsage?> DurchsageAsync(Guid id, CancellationToken ct);

    Task<Durchsageaufnahme?> AufnahmeAsync(Guid durchsageId, CancellationToken ct);

    Task<IReadOnlyList<Stummschaltung>> StummAsync(Guid einsatzId, CancellationToken ct);

    Task<IReadOnlyList<Gastlink>> GastlinksAsync(Guid einsatzId, CancellationToken ct);

    Task<Gastlink?> GastlinkAsync(string tokenHash, CancellationToken ct);

    Task<Mailpostfach> PostfachAsync(CancellationToken ct);

    Task<IReadOnlyList<Mailregel>> MailregelnAsync(CancellationToken ct);

    Task<IReadOnlyList<Maileingang>> MaileingaengeAsync(int anzahl, CancellationToken ct);

    Task<bool> MaileingangBekanntAsync(string kennung, CancellationToken ct);

    /// <summary>Verlauf auf die neusten Einträge kürzen.</summary>
    Task MaileingaengeKuerzenAsync(int behalten, CancellationToken ct);

    Task<IReadOnlyList<Geraetezustand>> GeraeteAsync(Guid? kontoId, CancellationToken ct);

    Task<Erreichbarkeitseinstellungen> ErreichbarkeitAsync(CancellationToken ct);

    void Hinzufuegen(Kanal kanal);

    void Hinzufuegen(FunkTyp typ);

    void Hinzufuegen(EinsatzFunk funk);

    void Hinzufuegen(Durchsage durchsage, Durchsageaufnahme aufnahme);

    void Hinzufuegen(Stummschaltung stumm);

    void Hinzufuegen(Gastlink link);

    void Hinzufuegen(Mailregel regel);

    void Hinzufuegen(Maileingang eingang);

    void Hinzufuegen(Geraetezustand geraet);

    void Entfernen(Stummschaltung stumm);

    void Entfernen(Geraetezustand geraet);

    /// <summary>Aufnahmen der Durchsagen löschen (FK-09).</summary>
    Task AufnahmenLoeschenAsync(IReadOnlyCollection<Guid> durchsagen, CancellationToken ct);

    /// <summary>Konto gelöscht: gemeldete Geräte der Person entfernen.</summary>
    Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Liest eine E-Mail im Rohformat (RFC 5322).</summary>
public interface IMailleser
{
    /// <summary>Gelesene E-Mail mit Message-Id; null bei unlesbarem Inhalt.</summary>
    Mailinhalt? Lesen(ReadOnlySpan<byte> roh);
}

/// <summary>Gelesene E-Mail.</summary>
/// <param name="MessageId">Message-Id oder leer.</param>
/// <param name="Mail">Inhalt für die Auswertung.</param>
public sealed record Mailinhalt(string? MessageId, Alarmmail Mail);

/// <summary>Abruf eines IMAP-Postfachs (EM-02).</summary>
public interface IImapPostfach
{
    /// <summary>
    /// Neue E-Mails seit <paramref name="letzteUid"/>; beim ersten Abruf (letzteUid &lt; 0 oder andere UIDVALIDITY)
    /// nur den Stand merken, damit alte E-Mails keinen Alarm auslösen.
    /// </summary>
    Task<Imapabruf> AbrufenAsync(Imapzugang zugang, long uidValidity, long letzteUid, int hoechstens, CancellationToken ct);
}

/// <summary>Zugang zum Postfach; Passwort im Klartext nur im Speicher.</summary>
public sealed record Imapzugang(string Host, int Port, string Sicherheit, string Benutzer, string Passwort, string Ordner);

/// <summary>Ergebnis eines Abrufs.</summary>
/// <param name="UidValidity">UIDVALIDITY des Ordners.</param>
/// <param name="LetzteUid">Höchste gesehene UID.</param>
/// <param name="Mails">Neue E-Mails.</param>
/// <param name="Fehler">Code eines Fehlers oder leer.</param>
public sealed record Imapabruf(long UidValidity, long LetzteUid, IReadOnlyList<Mailinhalt> Mails, string? Fehler);

/// <summary>Verwaltung eines LiveKit-Servers (FK-14, Verbindungstest).</summary>
public interface ILivekitServer
{
    /// <summary>Verbindung und Zugangsdaten prüfen; null bei Erfolg, sonst Fehlercode.</summary>
    Task<string?> PruefenAsync(Medienzugang zugang, CancellationToken ct);

    /// <summary>Sprechrecht einer Person im Raum setzen.</summary>
    Task<bool> SprechenAsync(Medienzugang zugang, string raum, string identitaet, bool sprechen, CancellationToken ct);
}

/// <summary>Zugang zu LiveKit; Geheimnis im Klartext nur im Speicher.</summary>
public sealed record Medienzugang(string Url, string Schluessel, string Geheimnis);

/// <summary>Transkription einer Aufnahme (FK-08).</summary>
public interface ITranskription
{
    /// <summary>Text; null bei Fehler.</summary>
    Task<string?> TranskribierenAsync(Transkriptionszugang zugang, byte[] audio, string format, CancellationToken ct);
}

/// <summary>Zugang zum Transkriptionsdienst.</summary>
public sealed record Transkriptionszugang(string Url, string Modell, string? Schluessel);

/// <summary>Warteschlange für Transkriptionen im Hintergrund.</summary>
public interface ITranskriptionsauftraege
{
    void Einreihen(MandantId mandant, string verbindungsname, Guid durchsageId);
}
