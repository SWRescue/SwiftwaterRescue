using System.Net.Sockets;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Swiftwater.Infrastructure;
using Swiftwater.Kommunikation.Application;
using Swiftwater.Kommunikation.Domain;

namespace Swiftwater.Kommunikation.Infrastructure.Dienste;

/// <summary>Einstellungen des Moduls (Abschnitt «Kommunikation»).</summary>
public sealed class KommunikationKonfiguration
{
    public const string Abschnitt = "Kommunikation";

    /// <summary>Nur Entwicklung und Tests: Postfach, Medienserver und Transkription auch im internen Netz.</summary>
    public bool InterneAdressenErlaubt { get; set; }
}

/// <summary>Liest E-Mails mit MimeKit.</summary>
internal sealed class Mailleser : IMailleser
{
    public Mailinhalt? Lesen(ReadOnlySpan<byte> roh)
    {
        try
        {
            using var ms = new MemoryStream(roh.ToArray());
            return Lesen(MimeMessage.Load(ms));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public static Mailinhalt? Lesen(MimeMessage m)
    {
        var absender = m.From.Mailboxes.FirstOrDefault()?.Address?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(absender))
        {
            return null;
        }

        var text = m.TextBody ?? HtmlOhneTags(m.HtmlBody) ?? string.Empty;
        var datum = m.Date == DateTimeOffset.MinValue ? (DateTimeOffset?)null : m.Date.ToUniversalTime();
        var bestaetigt = Mailpruefung.Bestaetigt(m.Headers.Where(h => h.Id == HeaderId.AuthenticationResults).Select(h => h.Value));
        return new Mailinhalt(m.MessageId, new Alarmmail(absender, m.Subject ?? string.Empty, text.Length > 20000 ? text[..20000] : text, datum, bestaetigt));
    }

    // Inline-Tags (<b>, <span>) trennen keine Wörter; Absätze und Zeilenumbrüche werden zu Leerzeichen
    private static string? HtmlOhneTags(string? html) =>
        html is null
            ? null
            : System.Text.RegularExpressions.Regex.Replace(
                System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(
                    System.Text.RegularExpressions.Regex.Replace(html, @"<(br|/p|/div|/li|/tr|/h\d)\b[^>]*>", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200)),
                    "<[^>]+>", string.Empty, System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(200))),
                @"[ \t]+", " ", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(200)).Trim();
}

/// <summary>Abruf über IMAP mit MailKit; nur lesend, verbindet nur ins öffentliche Netz (EM-07).</summary>
internal sealed partial class ImapPostfach(IOptions<KommunikationKonfiguration> konfiguration, ILogger<ImapPostfach> log) : IImapPostfach
{
    public async Task<Imapabruf> AbrufenAsync(Imapzugang z, long uidValidity, long letzteUid, int hoechstens, CancellationToken ct)
    {
        using var zeitlimit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        zeitlimit.CancelAfter(TimeSpan.FromSeconds(30));
        var t = zeitlimit.Token;
        using var client = new ImapClient { Timeout = 20000 };
        string schritt = "mail.verbindung_fehler";
        try
        {
            var socket = await Netzschutz.VerbindenAsync(z.Host, z.Port, konfiguration.Value.InterneAdressenErlaubt, t);
            await client.ConnectAsync(socket, z.Host, z.Port, z.Sicherheit == Mailpostfach.SicherheitStarttls ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect, t);
            schritt = "mail.anmeldung_fehler";
            await client.AuthenticateAsync(z.Benutzer, z.Passwort, t);
            schritt = "mail.ordner_fehler";
            var ordner = await client.GetFolderAsync(z.Ordner, t);
            await ordner.OpenAsync(FolderAccess.ReadOnly, t);
            var validity = (long)ordner.UidValidity;
            var alle = await ordner.SearchAsync(SearchQuery.All, t);
            var hoechste = alle.Count == 0 ? 0 : (long)alle.Max(u => u.Id);

            // Erster Abruf oder anderer Ordnerstand: nur den Stand merken (EM-06)
            if (letzteUid < 0 || validity != uidValidity || hoechstens <= 0)
            {
                await client.DisconnectAsync(true, t);
                return new Imapabruf(validity, hoechste, [], null);
            }

            schritt = "mail.abruf_fehler";
            var neue = alle.Where(u => u.Id > letzteUid).OrderBy(u => u.Id).Take(hoechstens).ToList();
            var mails = new List<Mailinhalt>();
            var zuletzt = letzteUid;
            foreach (var uid in neue)
            {
                var m = await ordner.GetMessageAsync(uid, t);
                if (Mailleser.Lesen(m) is { } inhalt)
                {
                    mails.Add(inhalt);
                }

                zuletzt = uid.Id;
            }

            await client.DisconnectAsync(true, t);
            return new Imapabruf(validity, zuletzt, mails, null);
        }
        catch (Exception ex) when (ex is ImapCommandException or ImapProtocolException or AuthenticationException or SocketException or IOException
                                       or HttpRequestException or SslHandshakeException or FolderNotFoundException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            LogFehler(log, schritt, ex.GetType().Name);
            return new Imapabruf(uidValidity, letzteUid, [], schritt);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "IMAP-Abruf fehlgeschlagen: {Schritt} ({Art})")]
    private static partial void LogFehler(ILogger logger, string schritt, string art);
}
