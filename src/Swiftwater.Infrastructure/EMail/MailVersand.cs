using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.EMail;

/// <summary>
/// Versand über SMTP (<c>Mail:Smtp:Host</c>, <c>Port</c> 587 mit STARTTLS, <c>Benutzer</c>, <c>Passwort</c>, <c>Absender</c>).
/// Ohne SMTP: in der Entwicklung steht der Text im Protokoll, sonst nur eine Warnung ohne Inhalt.
/// </summary>
internal sealed partial class MailVersand(IConfiguration konfiguration, IHostEnvironment umgebung, ILogger<MailVersand> logger) : IMailVersand
{
    public async Task SendenAsync(Mail mail, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mail);
        var smtp = konfiguration.GetSection("Mail:Smtp");
        var host = smtp["Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            if (umgebung.IsDevelopment())
            {
                LogEntwicklung(logger, mail.An, mail.Betreff, mail.Text);
            }
            else
            {
                LogKeinSmtp(logger, mail.Betreff);
            }

            return;
        }

        using var client = new SmtpClient(host, smtp.GetValue("Port", 587)) { EnableSsl = smtp.GetValue("Ssl", true) };
        var benutzer = smtp["Benutzer"];
        if (!string.IsNullOrEmpty(benutzer))
        {
            client.Credentials = new NetworkCredential(benutzer, smtp["Passwort"]);
        }

        var absender = smtp["Absender"] is { Length: > 0 } a ? a : benutzer ?? "swiftwater@localhost";
        using var nachricht = new MailMessage(absender, mail.An, mail.Betreff, mail.Text);
        try
        {
            await client.SendMailAsync(nachricht, ct);
        }
        catch (SmtpException fehler)
        {
            // Der Ablauf (z. B. «Passwort vergessen») antwortet trotzdem gleich; Fehler nur protokollieren.
            LogFehler(logger, fehler, mail.Betreff);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "E-Mail (Entwicklung, nicht versendet) an {An}: {Betreff}\n{Text}")]
    private static partial void LogEntwicklung(ILogger logger, string an, string betreff, string text);

    [LoggerMessage(Level = LogLevel.Warning, Message = "E-Mail «{Betreff}» nicht versendet: Mail:Smtp:Host fehlt")]
    private static partial void LogKeinSmtp(ILogger logger, string betreff);

    [LoggerMessage(Level = LogLevel.Error, Message = "E-Mail «{Betreff}» nicht versendet")]
    private static partial void LogFehler(ILogger logger, Exception fehler, string betreff);
}
