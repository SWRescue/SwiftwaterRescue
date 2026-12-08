namespace Swiftwater.SharedKernel;

/// <summary>Eine E-Mail als reiner Text.</summary>
/// <param name="An">Adresse des Empfängers.</param>
/// <param name="Betreff">Betreff.</param>
/// <param name="Text">Inhalt als Text.</param>
public sealed record Mail(string An, string Betreff, string Text);

/// <summary>
/// Versand von E-Mails; umgesetzt in Swiftwater.Infrastructure (SMTP). Ohne Einstellung wird nichts
/// versandt, lokal nur protokolliert.
/// </summary>
public interface IMailVersand
{
    Task SendenAsync(Mail mail, CancellationToken ct);
}

/// <summary>
/// Schützt Geheimnisse, die eine Organisation in der Verwaltung einträgt (Passwort des Postfachs, Secret des
/// Medienservers), mit ASP.NET Core Data Protection. Gespeichert wird nur der geschützte Text; die Schlüssel liegen
/// ausserhalb der Datenbank (ADR 0022).
/// </summary>
public interface IGeheimnisschutz
{
    /// <summary>Verschlüsselt den Klartext.</summary>
    string Schuetzen(string klartext);

    /// <summary>Entschlüsselt; leer bei fehlendem oder nicht mehr lesbarem Text.</summary>
    string? Lesen(string? geschuetzt);
}
