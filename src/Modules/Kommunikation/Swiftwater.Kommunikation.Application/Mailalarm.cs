using System.Security.Cryptography;
using System.Text;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Kommunikation.Contracts;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Application;

public sealed record MailalarmAbfrage;

public sealed record MailpostfachBefehl(MailpostfachAnfrage Daten);

public sealed record MailregelBefehl(Guid EinsatztypId, MailregelDto Daten);

public sealed record MailschluesselBefehl;

public sealed record MailtestBefehl;

public sealed record MailabrufBefehl;

public sealed record MailpruefenBefehl(MailpruefungAnfrage Daten);

public sealed record MailWebhookBefehl(string? Schluessel, byte[] Roh);

/// <summary>Verwaltung des E-Mail-Alarms (EM-08) und Eingang über den Webhook (EM-07). Rechte der Verwaltung prüfen die Endpunkte.</summary>
public sealed class MailalarmVerwaltung(
    IKommunikationSpeicher speicher,
    IEinsatzkonfiguration konfiguration,
    IGeheimnisschutz schutz,
    IImapPostfach imap,
    IMailleser leser,
    ISystemstart system,
    Mailverarbeitung verarbeitung,
    TimeProvider zeit) :
    IHandler<MailalarmAbfrage, MailalarmDto>,
    IHandler<MailpostfachBefehl, Erledigt>,
    IHandler<MailregelBefehl, Erledigt>,
    IHandler<MailschluesselBefehl, MailschluesselDto>,
    IHandler<MailtestBefehl, VerbindungstestDto>,
    IHandler<MailabrufBefehl, MailabrufDto>,
    IHandler<MailpruefenBefehl, MailpruefungDto>,
    IHandler<MailWebhookBefehl, MailabrufDto>
{
    public const int Verlauf = 30;

    public async Task<Result<MailalarmDto>> Handle(MailalarmAbfrage anfrage, CancellationToken ct)
    {
        var p = await speicher.PostfachAsync(ct);
        var regeln = await speicher.MailregelnAsync(ct);
        var k = await konfiguration.KonfigurationAsync(ct);
        var verlauf = await speicher.MaileingaengeAsync(Verlauf, ct);
        return new MailalarmDto(
            new MailpostfachDto(p.ImapAn, p.Host, p.Port, p.Sicherheit, p.Benutzer, !string.IsNullOrEmpty(p.Passwort), p.Ordner, p.IntervallS, p.MaxAlterMin,
                !string.IsNullOrEmpty(p.SchluesselHash), p.LetzterAbruf, p.LetzterFehler),
            [.. k.Einsatztypen.OrderBy(t => t.Reihenfolge).Select(t => regeln.FirstOrDefault(r => r.EinsatztypId == t.Id) ?? Mailregel.Neu(t.Id))
                .Select(r => new MailregelDto(r.EinsatztypId, r.An, r.Schluesselwoerter, r.AuchImText, r.Absender, r.NurBestaetigt, r.MitText, r.Pls, r.Gruppen))],
            [.. verlauf.Select(m => new MaileingangDto(m.Zeit, m.Datum, m.Absender, m.Betreff, m.Weg, m.Ergebnis, m.EinsatztypId, m.EinsatzId))]);
    }

    public async Task<Result<Erledigt>> Handle(MailpostfachBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var p = await speicher.PostfachAsync(ct);
        var r = p.Aendern(
            new MailpostfachWerte(
                d.ImapAn, d.Host, d.Port, (d.Sicherheit ?? Mailpostfach.SicherheitSsl).Trim().ToLowerInvariant(), d.Benutzer,
                string.IsNullOrEmpty(d.Passwort) ? null : schutz.Schuetzen(d.Passwort), d.Ordner, d.IntervallS, d.MaxAlterMin),
            zeit.GetUtcNow());
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(MailregelBefehl anfrage, CancellationToken ct)
    {
        if (await konfiguration.EinsatztypAsync(anfrage.EinsatztypId, ct) is null)
        {
            return Fehler.NichtGefunden("einsatz.typ_unbekannt", "Diesen Einsatztyp gibt es nicht.");
        }

        var d = anfrage.Daten;
        var regel = (await speicher.MailregelnAsync(ct)).FirstOrDefault(r => r.EinsatztypId == anfrage.EinsatztypId);
        if (regel is null)
        {
            regel = Mailregel.Neu(anfrage.EinsatztypId);
            speicher.Hinzufuegen(regel);
        }

        var r = regel.Aendern(new MailregelWerte(d.An, d.Schluesselwoerter, d.AuchImText, d.Absender, d.NurBestaetigt, d.MitText, d.Pls, d.Gruppen));
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<MailschluesselDto>> Handle(MailschluesselBefehl anfrage, CancellationToken ct)
    {
        var p = await speicher.PostfachAsync(ct);
        var schluessel = Geheimtoken.Neu();
        p.SchluesselSetzen(Geheimtoken.Hash(schluessel), zeit.GetUtcNow());
        await speicher.SpeichernAsync(ct);
        return new MailschluesselDto(schluessel);
    }

    public async Task<Result<VerbindungstestDto>> Handle(MailtestBefehl anfrage, CancellationToken ct)
    {
        var p = await speicher.PostfachAsync(ct);
        if (Mailverarbeitung.Zugang(p, schutz) is not { } z)
        {
            return new VerbindungstestDto(false, "mail.unvollstaendig");
        }

        // Nur verbinden und den Stand lesen, nichts verarbeiten
        var r = await imap.AbrufenAsync(z, 0, -1, 0, ct);
        return new VerbindungstestDto(r.Fehler is null, r.Fehler);
    }

    public async Task<Result<MailabrufDto>> Handle(MailabrufBefehl anfrage, CancellationToken ct)
    {
        var p = await speicher.PostfachAsync(ct);
        if (!p.ImapBereit)
        {
            return new MailabrufDto(0, "mail.unvollstaendig");
        }

        return await verarbeitung.AbrufenAsync(ct);
    }

    public async Task<Result<MailpruefungDto>> Handle(MailpruefenBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        Alarmmail mail;
        if (!string.IsNullOrWhiteSpace(d.Roh))
        {
            var bytes = Encoding.UTF8.GetBytes(d.Roh);
            if (bytes.Length > Mailverarbeitung.MaxBytes || leser.Lesen(bytes) is not { } inhalt)
            {
                return Fehler.Validierung("mail.unlesbar", "Die E-Mail lässt sich nicht lesen.");
            }

            mail = inhalt.Mail;
        }
        else
        {
            mail = new Alarmmail((d.Absender ?? string.Empty).Trim().ToLowerInvariant(), d.Betreff ?? string.Empty, d.Text ?? string.Empty, null, true);
        }

        // Prüfen ohne Start: Alter und Einrichtung zählen nicht
        var e = Mailpruefung.Auswerten(mail, await verarbeitung.RegelnAsync(ct), int.MaxValue / 2, null, zeit.GetUtcNow());
        var laeuft = e.EinsatztypId is { } typ && e.Ergebnis == Mailergebnis.Passt && await system.LaufenderEinsatzAsync(typ, ct) is not null;
        return new MailpruefungDto(e.Ergebnis, e.EinsatztypId, e.Meldung, e.Pls?.Breite, e.Pls?.Laenge, laeuft);
    }

    public async Task<Result<MailabrufDto>> Handle(MailWebhookBefehl anfrage, CancellationToken ct)
    {
        var p = await speicher.PostfachAsync(ct);
        if (!Geheimtoken.Passt(anfrage.Schluessel, p.SchluesselHash))
        {
            return Mailverarbeitung.SchluesselFalsch;
        }

        if (anfrage.Roh.Length is 0 or > Mailverarbeitung.MaxBytes || leser.Lesen(anfrage.Roh) is not { } inhalt)
        {
            return Fehler.Validierung("mail.unlesbar", "Die E-Mail lässt sich nicht lesen.");
        }

        await verarbeitung.VerarbeitenAsync(inhalt, "webhook", ct);
        return new MailabrufDto(1, null);
    }
}

/// <summary>Verarbeitung eingegangener E-Mails: Regeln prüfen, Einsatz starten oder im laufenden vermerken (EM-01 bis EM-07).</summary>
public sealed class Mailverarbeitung(
    IKommunikationSpeicher speicher,
    IEinsatzkonfiguration konfiguration,
    IGeheimnisschutz schutz,
    IImapPostfach imap,
    ISystemstart system,
    IEinsatzZugriff einsaetze,
    IEinsatzorte orte,
    TimeProvider zeit,
    IApplikationslog log)
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int JeAbruf = 20;

    public static readonly Fehler SchluesselFalsch = Fehler.NichtAngemeldet("mail.schluessel", "Der Schlüssel ist ungültig.");

    public static Imapzugang? Zugang(Mailpostfach p, IGeheimnisschutz schutz) =>
        !string.IsNullOrEmpty(p.Host) && !string.IsNullOrEmpty(p.Benutzer) && schutz.Lesen(p.Passwort) is { } pw
            ? new Imapzugang(p.Host, p.Port, p.Sicherheit, p.Benutzer, pw, p.Ordner)
            : null;

    public async Task<IReadOnlyList<Regelstand>> RegelnAsync(CancellationToken ct)
    {
        var typen = (await konfiguration.KonfigurationAsync(ct)).Einsatztypen;
        return [.. (await speicher.MailregelnAsync(ct))
            .Select(r => (Regel: r, Typ: typen.FirstOrDefault(t => t.Id == r.EinsatztypId)))
            .Where(x => x.Typ is not null)
            .Select(x => new Regelstand(x.Regel, x.Typ!.Reihenfolge, x.Typ.Aktiv))];
    }

    /// <summary>Postfach abrufen (vorher als abgerufen markieren, damit parallele Anfragen nicht doppelt abrufen).</summary>
    public async Task<MailabrufDto> AbrufenAsync(CancellationToken ct)
    {
        var p = await speicher.PostfachAsync(ct);
        if (Zugang(p, schutz) is not { } z)
        {
            p.Abgerufen(p.UidValidity, p.LetzteUid, "mail.unvollstaendig");
            await speicher.SpeichernAsync(ct);
            return new MailabrufDto(0, "mail.unvollstaendig");
        }

        p.Abrufen(zeit.GetUtcNow());
        await speicher.SpeichernAsync(ct);
        var r = await imap.AbrufenAsync(z, p.UidValidity, p.LetzteUid, JeAbruf, ct);
        if (r.Fehler is not null && r.Fehler != p.LetzterFehler)
        {
            await log.SchreibenAsync(Logstufe.Warnung, "mailalarm", $"IMAP-Abruf fehlgeschlagen: {r.Fehler}", null, ct);
        }
        foreach (var m in r.Mails)
        {
            await VerarbeitenAsync(m, "imap", ct);
        }

        p.Abgerufen(r.UidValidity, r.LetzteUid, r.Fehler);
        await speicher.SpeichernAsync(ct);
        return new MailabrufDto(r.Mails.Count, r.Fehler);
    }

    public async Task VerarbeitenAsync(Mailinhalt inhalt, string weg, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var m = inhalt.Mail;
        var kennung = Kennung(inhalt);
        Maileingang eingang;
        if (await speicher.MaileingangBekanntAsync(kennung, ct))
        {
            eingang = Maileingang.Neu(kennung + ":" + Guid.NewGuid().ToString("N")[..8], jetzt, m.Datum, m.Absender, m.Betreff, weg,
                new Mailentscheid(Mailergebnis.Doppelt, null, null, null));
            speicher.Hinzufuegen(eingang);
            await AbschliessenAsync(ct);
            return;
        }

        var p = await speicher.PostfachAsync(ct);
        var e = Mailpruefung.Auswerten(m, await RegelnAsync(ct), p.MaxAlterMin, p.Eingerichtet, jetzt);
        eingang = Maileingang.Neu(kennung, jetzt, m.Datum, m.Absender, m.Betreff, weg, e);
        speicher.Hinzufuegen(eingang);
        if (e.Ergebnis == Mailergebnis.Passt && e.EinsatztypId is { } typ)
        {
            try
            {
                await AusfuehrenAsync(eingang, e, typ, m, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await log.SchreibenAsync(Logstufe.Fehler, "mailalarm", $"Start aus E-Mail fehlgeschlagen: {ex.GetType().Name}", null, ct);
                eingang.Ausgefuehrt(Mailergebnis.Fehler, null);
            }
        }

        await AbschliessenAsync(ct);
    }

    private async Task AusfuehrenAsync(Maileingang eingang, Mailentscheid e, Guid typ, Alarmmail m, CancellationToken ct)
    {
        // EM-06: läuft schon ein Einsatz dieses Typs, nur im Log vermerken
        if (await system.LaufenderEinsatzAsync(typ, ct) is { } laufend)
        {
            await einsaetze.LoggenAsync(laufend, null, "mail", new Dictionary<string, string> { ["absender"] = m.Absender, ["betreff"] = Kurz(m.Betreff) }, ct);
            await einsaetze.GeaendertAsync(laufend, ct);
            eingang.Ausgefuehrt(Mailergebnis.Vermerkt, laufend);
            return;
        }

        var regel = (await speicher.MailregelnAsync(ct)).First(r => r.EinsatztypId == typ);
        var start = await system.StartenAsync(new Systemstart(typ, e.Meldung ?? m.Betreff, m.Datum, regel.Gruppen, "E-Mail " + m.Absender), ct);
        if (!start.IstErfolg)
        {
            eingang.Ausgefuehrt(Mailergebnis.Fehler, null);
            return;
        }

        eingang.Ausgefuehrt(Mailergebnis.Gestartet, start.Wert);
        await log.SchreibenAsync(Logstufe.Info, "mailalarm", "Einsatz aus E-Mail gestartet", null, ct);
        if (e.Pls is { } pls)
        {
            var einsatz = await system.EinsatzAsync(start.Wert, ct);
            await orte.SystemPlsAsync(start.Wert, einsatz?.Alarmzeit ?? zeit.GetUtcNow(), pls.Breite, pls.Laenge, ct);
        }
    }

    private async Task AbschliessenAsync(CancellationToken ct)
    {
        await speicher.SpeichernAsync(ct);
        await speicher.MaileingaengeKuerzenAsync(200, ct);
    }

    /// <summary>Kennung gegen Doppelte: Hash der Message-Id, ohne sie den Hash aus Absender, Datum und Betreff.</summary>
    internal static string Kennung(Mailinhalt i)
    {
        var grund = !string.IsNullOrWhiteSpace(i.MessageId)
            ? i.MessageId.Trim().Trim('<', '>')
            : $"{i.Mail.Absender}|{i.Mail.Datum:O}|{i.Mail.Betreff}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(grund)));
    }

    private static string Kurz(string s) => s.Length > 200 ? s[..200] : s;
}
