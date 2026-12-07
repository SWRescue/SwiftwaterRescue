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
