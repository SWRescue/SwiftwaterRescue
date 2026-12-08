using System.Text;
using System.Text.Json;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.Kommunikation.Infrastructure.Dienste;

namespace Swiftwater.Kommunikation.Tests;

public sealed class KommunikationTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly TimeZoneInfo Zuerich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    private static Regelstand Regel(int reihenfolge, string[] woerter, string[] absender, bool nurBestaetigt = false, bool pls = false, bool mitText = false, bool aktiv = true)
    {
        var r = Mailregel.Neu(Guid.NewGuid());
        Assert.True(r.Aendern(new MailregelWerte(true, woerter, false, absender, nurBestaetigt, mitText, pls, null)).IstErfolg);
        return new Regelstand(r, reihenfolge, aktiv);
    }

    [Fact]
    public void Absender_als_Adresse_oder_Domain_mit_Subdomains()
    {
        Assert.True(Mailpruefung.AbsenderErlaubt(["alarm.ch"], "ELZ@kapo.alarm.ch"));
        Assert.True(Mailpruefung.AbsenderErlaubt(["elz@kapo.ch"], "elz@kapo.ch"));
        Assert.False(Mailpruefung.AbsenderErlaubt(["elz@kapo.ch"], "andere@kapo.ch"));
        Assert.False(Mailpruefung.AbsenderErlaubt(["alarm.ch"], "x@falscher-alarm.ch"));
        Assert.False(Mailpruefung.AbsenderGueltig("kein absender"));
    }

    [Fact]
    public void Schluesselwort_vor_Typ_ohne_Schluesselwort()
    {
        var ohne = Regel(1, [], ["kapo.ch"]);
        var mit = Regel(2, ["Wasserrettung"], ["kapo.ch"]);
        var mail = new Alarmmail("elz@kapo.ch", "ALARM Wasserrettung Aare", "Text", Jetzt, false);
        var e = Mailpruefung.Auswerten(mail, [ohne, mit], 30, null, Jetzt);
        Assert.Equal(Mailergebnis.Passt, e.Ergebnis);
        Assert.Equal(mit.Regel.EinsatztypId, e.EinsatztypId);

        var anders = Mailpruefung.Auswerten(mail with { Betreff = "Übung" }, [ohne, mit], 30, null, Jetzt);
        Assert.Equal(ohne.Regel.EinsatztypId, anders.EinsatztypId);

        // ganzes Wort: «Wasserrettungsdienst» trifft «Wasserrettung» nicht
        var teil = Mailpruefung.Auswerten(mail with { Betreff = "Wasserrettungsdienst" }, [mit], 30, null, Jetzt);
        Assert.Equal(Mailergebnis.KeinTyp, teil.Ergebnis);
    }

    [Fact]
    public void Absender_Alter_und_Bestaetigung()
    {
        var r = Regel(1, [], ["kapo.ch"], nurBestaetigt: true);
        var mail = new Alarmmail("elz@kapo.ch", "Alarm", string.Empty, Jetzt, false);
        Assert.Equal(Mailergebnis.Absender, Mailpruefung.Auswerten(mail with { Absender = "x@spam.ch" }, [r], 30, null, Jetzt).Ergebnis);
        Assert.Equal(Mailergebnis.ZuAlt, Mailpruefung.Auswerten(mail with { Datum = Jetzt.AddMinutes(-31) }, [r], 30, null, Jetzt).Ergebnis);
        Assert.Equal(Mailergebnis.ZuAlt, Mailpruefung.Auswerten(mail, [r], 30, Jetzt.AddMinutes(1), Jetzt).Ergebnis);
        Assert.Equal(Mailergebnis.NichtBestaetigt, Mailpruefung.Auswerten(mail, [r], 30, null, Jetzt).Ergebnis);
        Assert.Equal(Mailergebnis.Passt, Mailpruefung.Auswerten(mail with { Bestaetigt = true }, [r], 30, null, Jetzt).Ergebnis);
        Assert.Equal(Mailergebnis.KeinTyp, Mailpruefung.Auswerten(mail, [Regel(1, [], ["kapo.ch"], aktiv: false)], 30, null, Jetzt).Ergebnis);
    }

    [Fact]
    public void Bestaetigung_nur_im_obersten_Header()
    {
        Assert.True(Mailpruefung.Bestaetigt(["mx.cyon.ch; spf=pass smtp.mailfrom=kapo.ch; dkim=none"]));
        Assert.False(Mailpruefung.Bestaetigt(["mx.cyon.ch; spf=fail", "fremd; dkim=pass"]));
        Assert.False(Mailpruefung.Bestaetigt([]));
    }

    [Fact]
    public void Meldung_und_Pls_aus_der_Mail()
    {
        var r = Regel(1, [], ["kapo.ch"], pls: true, mitText: true);
        var mail = new Alarmmail("elz@kapo.ch", "Person in Aare", "Ort: 2'600'000 / 1'200'000", Jetzt, false);
        var e = Mailpruefung.Auswerten(mail, [r], 30, null, Jetzt);
        Assert.Equal("Person in Aare\nOrt: 2'600'000 / 1'200'000", e.Meldung);
        Assert.NotNull(e.Pls);
        Assert.Equal(46.951, e.Pls!.Value.Breite, 3);
        Assert.Equal(7.439, e.Pls.Value.Laenge, 3);
    }

    [Theory]
    [InlineData("LV95 2600000 1200000", 46.951, 7.439)]
    [InlineData("LV03 600000/200000", 46.951, 7.439)]
    [InlineData("https://map.geo.admin.ch/?lat=46.94812&lon=7.44711", 46.948, 7.447)]
    [InlineData("Position 47.3769, 8.5417", 47.377, 8.542)]
    public void Koordinaten_finden(string text, double breite, double laenge)
    {
        var k = Koordinaten.Finden(text);
        Assert.NotNull(k);
        Assert.Equal(breite, k!.Value.Breite, 3);
        Assert.Equal(laenge, k.Value.Laenge, 3);
    }

    [Theory]
    [InlineData("Keine Koordinaten, nur 12 Personen und 3 Boote")]
    [InlineData("Telefon 079 123 45 67")]
    public void Keine_Koordinaten(string text) => Assert.Null(Koordinaten.Finden(text));

    private static Geraetezustand Geraet(string plattform = "Android", bool kritisch = true, bool push = true, string version = "1.4.0")
    {
        var g = Geraetezustand.Neu(Guid.NewGuid(), "abc").Wert;
        Assert.True(g.Melden(new Zustandsmeldung(plattform, "Pixel", version, true, push, "immer", kritisch, false, true, null), Jetzt).IstErfolg);
        return g;
    }

    [Fact]
    public void Ampel_nach_Zustand()
    {
        Assert.Equal((Ampel.Gruen, 0), Kurz(Ampel.Bewerten(Geraet(), "1.4", Jetzt)));
        var gelb = Ampel.Bewerten(Geraet(kritisch: false, version: "1.3.9"), "1.4", Jetzt);
        Assert.Equal(Ampel.Gelb, gelb.Stufe);
        Assert.Equal(["kritisch_aus", "version"], gelb.Gruende);
        Assert.Equal(Ampel.Rot, Ampel.Bewerten(Geraet(push: false), null, Jetzt).Stufe);
        Assert.Equal(Ampel.Gelb, Ampel.Person([Ampel.Rot, Ampel.Gelb]));
        Assert.Equal(Ampel.Rot, Ampel.Person([]));
    }

    [Fact]
    public void Stiller_Test_ohne_Quittung_nach_24_Stunden()
    {
        var android = Geraet();
        var ios = Geraet("Ios");
        android.TestSenden(Jetzt.AddHours(-25));
        ios.TestSenden(Jetzt.AddHours(-25));
        Assert.Equal(Ampel.Rot, Ampel.Bewerten(android, null, Jetzt).Stufe);
        Assert.Equal(Ampel.Gelb, Ampel.Bewerten(ios, null, Jetzt).Stufe);
        android.Quittieren(Jetzt.AddHours(-24));
        Assert.Equal(Ampel.Gruen, Ampel.Bewerten(android, null, Jetzt).Stufe);
        Assert.False(Geraetezustand.Neu(Guid.NewGuid(), " ").IstErfolg);
    }

    [Fact]
    public void Versionen_vergleichen()
    {
        Assert.True(Versionen.Kleiner("1.9.3", "1.10"));
        Assert.False(Versionen.Kleiner("2.0.0+45", "2.0"));
        Assert.True(Versionen.Kleiner("0.9", "1"));
    }

    private static Erreichbarkeitseinstellungen Plan(string rhythmus, int wochentag = 6, int uhrzeit = 600, int monatsWoche = 1, DateOnly? heute = null)
    {
        var e = Erreichbarkeitseinstellungen.Neu();
        Assert.True(e.Aendern(new Erreichbarkeitswerte(true, 7, null, true, wochentag, uhrzeit, rhythmus, monatsWoche, "Normal", null), heute ?? new DateOnly(2026, 12, 7)).IstErfolg);
        return e;
    }

    [Fact]
    public void Probealarm_woechentlich_in_Ortszeit_ueber_die_Sommerzeit()
    {
        var e = Plan(Erreichbarkeitseinstellungen.WocheJede);
        var t = Probealarmplan.Termine(e, Zuerich, new DateOnly(2027, 3, 20), 14).ToList();
        Assert.Equal(2, t.Count);
        Assert.Equal(new DateTimeOffset(2027, 3, 20, 10, 0, 0, TimeSpan.FromHours(1)), t[0]);
        Assert.Equal(new DateTimeOffset(2027, 3, 27, 10, 0, 0, TimeSpan.FromHours(1)), t[1]);
        var sommer = Probealarmplan.Termine(e, Zuerich, new DateOnly(2027, 4, 1), 7).Single();
        Assert.Equal(TimeSpan.FromHours(2), sommer.Offset);
        Assert.Equal(10, sommer.Hour);
    }

    [Fact]
    public void Probealarm_zweiwoechentlich_und_letzte_Woche_im_Monat()
    {
        // Bezugswoche ist die Woche der Änderung (Montag, 7.12.2026)
        var zwei = Plan(Erreichbarkeitseinstellungen.WocheZweite);
        var t = Probealarmplan.Termine(zwei, Zuerich, new DateOnly(2026, 12, 7), 28).Select(x => x.Day).ToList();
        Assert.Equal([12, 26], t);

        var letzte = Plan(Erreichbarkeitseinstellungen.Monat, monatsWoche: 5);
        var m = Probealarmplan.Termine(letzte, Zuerich, new DateOnly(2027, 1, 1), 31).Single();
        Assert.Equal(new DateTime(2027, 1, 30), m.Date);
    }

    [Fact]
    public void Probealarm_faellig_einmal_und_hoechstens_2_Stunden_spaeter()
    {
        var e = Plan(Erreichbarkeitseinstellungen.WocheJede);
        var termin = new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero); // 10:00 in Zürich
        Assert.Null(e.ProbealarmFaellig(termin.AddMinutes(-1), Zuerich));
        Assert.Equal(termin, e.ProbealarmFaellig(termin.AddMinutes(5), Zuerich));
        Assert.Null(e.ProbealarmFaellig(termin.AddHours(3), Zuerich));
        e.ProbealarmAusgeloest(termin);
        Assert.Null(e.ProbealarmFaellig(termin.AddMinutes(10), Zuerich));
        Assert.Equal(termin.AddDays(7), e.NaechsterProbealarm(termin.AddMinutes(10), Zuerich));
    }

    [Fact]
    public void Ungueltige_Einstellungen()
    {
        var e = Erreichbarkeitseinstellungen.Neu();
        var w = new Erreichbarkeitswerte(true, 7, "1.x", false, 6, 600, Erreichbarkeitseinstellungen.WocheJede, 1, "Normal", null);
        Assert.Equal("erreichbarkeit.version", e.Aendern(w, new DateOnly(2026, 12, 7)).Fehler!.Code);
        Assert.Equal("erreichbarkeit.bereich", e.Aendern(w with { Mindestversion = null, Uhrzeit = 1440 }, new DateOnly(2026, 12, 7)).Fehler!.Code);
        Assert.Equal("erreichbarkeit.wahl", e.Aendern(w with { Mindestversion = null, Stufe = "Laut" }, new DateOnly(2026, 12, 7)).Fehler!.Code);
    }

    [Fact]
    public void Livekit_Token_ist_signiert_und_beschraenkt()
    {
        var token = LivekitToken.Erzeugen("APIkey", "geheim-geheim-geheim-geheim-geheim", "person", "Anna", "raum", false, Jetzt, TimeSpan.FromHours(6));
        var teile = token.Split('.');
        Assert.Equal(3, teile.Length);
        using var inhalt = JsonDocument.Parse(Base64Url(teile[1]));
        var video = inhalt.RootElement.GetProperty("video");
        Assert.Equal("raum", video.GetProperty("room").GetString());
        Assert.False(video.GetProperty("canPublish").GetBoolean());
        Assert.Equal("APIkey", inhalt.RootElement.GetProperty("iss").GetString());
        Assert.Equal(Jetzt.AddHours(6).ToUnixTimeSeconds(), inhalt.RootElement.GetProperty("exp").GetInt64());

        var erwartet = Convert.ToBase64String(System.Security.Cryptography.HMACSHA256.HashData(Encoding.UTF8.GetBytes("geheim-geheim-geheim-geheim-geheim"), Encoding.ASCII.GetBytes($"{teile[0]}.{teile[1]}")))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Assert.Equal(erwartet, teile[2]);
    }

    [Fact]
    public void Geheimtoken_nur_als_Hash()
    {
        var t = Geheimtoken.Neu();
        var h = Geheimtoken.Hash(t);
        Assert.True(Geheimtoken.Passt(t, h));
        Assert.False(Geheimtoken.Passt(t + "x", h));
        Assert.False(Geheimtoken.Passt(null, h));
    }

    [Fact]
    public void Kanal_Rechte_nach_Zielgruppe()
    {
        var rolle = Guid.NewGuid();
        var k = Kanal.Neu("Boot", new Zielgruppe(false, false, [rolle], []), Zielgruppe.NurLeitung, 1).Wert;
        Assert.True(k.Hoert(false, rolle, null));
        Assert.False(k.Spricht(false, rolle, null));
        Assert.True(k.Spricht(true, null, null));
        Assert.False(k.Hoert(false, null, Guid.NewGuid()));
        Assert.Equal("funk.kanal_hoeren", Kanal.Neu("Leer", new Zielgruppe(false, false, [], []), Zielgruppe.Jede, 1).Fehler!.Code);
    }

    private static DurchsageNeu Neu(string format = "audio/webm;codecs=opus", int dauer = 5000, DateTimeOffset? aufgenommen = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, "Anna", [1, 2, 3], format, dauer, aufgenommen, Jetzt, 30, true);

    [Fact]
    public void Durchsage_pruefen_und_nachgesendet()
    {
        Assert.Equal("funk.format", Durchsage.Neu(Neu("video/mp4")).Fehler!.Code);
        Assert.Equal("funk.dauer", Durchsage.Neu(Neu(dauer: 40_000)).Fehler!.Code);
        var d = Durchsage.Neu(Neu(aufgenommen: Jetzt.AddMinutes(-5))).Wert;
        Assert.Equal("audio/webm", d.Format);
        Assert.Equal(Jetzt.AddMinutes(-5), d.Aufgenommen);
        Assert.Equal(Durchsage.TranskriptOffen, d.TranskriptStand);
        Assert.Equal(Jetzt, Durchsage.Neu(Neu(aufgenommen: Jetzt.AddMinutes(5))).Wert.Aufgenommen);
    }

    [Fact]
    public void Aufbewahrung_nach_dem_Einsatz()
    {
        var d = Durchsage.Neu(Neu()).Wert;
        d.Transkribiert("Person gesichtet");
        Assert.False(d.Aufbewahren(Aufbewahrung.Beides));
        Assert.True(d.Aufbewahren(Aufbewahrung.Transkript));
        Assert.False(d.Aufnahme);
        Assert.Equal("Person gesichtet", d.Transkript);
        Assert.False(d.Aufbewahren(Aufbewahrung.Nichts));
        Assert.Null(d.Transkript);
    }

    [Fact]
    public void Mail_lesen_mit_Absender_Text_und_Bestaetigung()
    {
        var roh = Encoding.UTF8.GetBytes("""
            Authentication-Results: mx.example.ch; spf=pass smtp.mailfrom=kapo.ch
            Message-ID: <a1@kapo.ch>
            From: ELZ <ELZ@Kapo.ch>
            To: alarm@example.ch
            Subject: =?utf-8?Q?Wasserrettung_Z=C3=BCrich?=
            Date: Tue, 08 Dec 2026 12:59:00 +0100
            Content-Type: text/html; charset=utf-8

            <p>Person in der <b>Limmat</b></p>
            """.Replace("\n", "\r\n", StringComparison.Ordinal));
        var m = new Mailleser().Lesen(roh);
        Assert.NotNull(m);
        Assert.Equal("a1@kapo.ch", m!.MessageId);
        Assert.Equal("elz@kapo.ch", m.Mail.Absender);
        Assert.Equal("Wasserrettung Zürich", m.Mail.Betreff);
        Assert.Contains("Person in der Limmat", m.Mail.Text, StringComparison.Ordinal);
        Assert.True(m.Mail.Bestaetigt);
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 11, 59, 0, TimeSpan.Zero), m.Mail.Datum);
    }

    private static (string, int) Kurz((string Stufe, IReadOnlyList<string> Gruende) a) => (a.Stufe, a.Gruende.Count);

    private static byte[] Base64Url(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + ((4 - (s.Length % 4)) % 4), '='));
    }
}
