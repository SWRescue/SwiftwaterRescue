using System.Net;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 2: Einsatzgruppen, Verfügbarkeit, Ausbildung, Personen, Profil, Einstellungen und Applikationslog.</summary>
public sealed class OrganisationTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private async Task<(HttpClient Client, MitgliedDto Mitglied)> MitgliedAsync(string name, params Guid[] rollen)
    {
        var admin = await AdminAsync();
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage(name, name, null, "Vorlaeufig-2026!", rollen))).LesenAsync<MitgliedDto>();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(name, "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-" + name + "-2026!"))).EnsureSuccessStatusCode();
        return (api.Mit(await _client.AnmeldenAsync(name, "Eigenes-" + name + "-2026!")), mitglied);
    }

    private async Task<RolleDto> RolleAsync(string name, params string[] rechte) =>
        await (await (await AdminAsync()).SendenAsync($"{Org}/rollen", new RolleSpeichernAnfrage(name, rechte, false))).LesenAsync<RolleDto>();

    private static FaehigkeitSpeichernAnfrage Faehigkeit(string name, string gueltigkeit = "monate", int wert = 12, string pflicht = "alle", bool selbst = false) =>
        new(name, "Wasser", null, 0, gueltigkeit, wert, 30, null, pflicht, null, selbst, true);

    [Fact]
    public async Task Antworten_tragen_Sicherheits_Header()
    {
        var antwort = await _client.HolenAsync("/api/health");

        Assert.Equal("nosniff", antwort.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", antwort.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin", antwort.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("geolocation=(self)", antwort.Headers.GetValues("Permissions-Policy").Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Versionen_zeigen_Geraete_nur_mit_Recht()
    {
        var admin = await AdminAsync();
        var (client, _) = await MitgliedAsync("versionsmitglied");

        var geraete = await (await admin.HolenAsync($"{Org}/versionen")).LesenAsync<List<GeraeteversionDto>>();

        Assert.Contains(geraete, g => g.Name == "versionsmitglied");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.HolenAsync($"{Org}/versionen")).StatusCode);
    }

    [Fact]
    public async Task Einsatzgruppen_anlegen_mit_freier_Farbe_und_nur_mit_Recht()
    {
        var admin = await AdminAsync();
        var (client, mitglied) = await MitgliedAsync("gruppenmitglied");

        var erste = await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Boot", null, false, true, [mitglied.KontoId]))).LesenAsync<GruppeDto>();
        var zweite = await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Ufer", null, true, true, []))).LesenAsync<GruppeDto>();
        Assert.NotEqual(erste.Farbe, zweite.Farbe);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("boot", null, false, true, []))).StatusCode);

        // Lesen dürfen alle Mitglieder, ändern nur mit Recht
        var gruppen = await (await client.HolenAsync($"{Org}/gruppen")).LesenAsync<List<GruppeDto>>();
        Assert.Contains(gruppen, g => g.Id == erste.Id && g.Mitglieder.Contains(mitglied.KontoId));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Eigene", null, false, true, []))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Konten.U($"{Org}/gruppen/{zweite.Id}"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Abwesenheit_macht_nicht_einsatzfaehig_und_die_Verwaltung_sieht_sie()
    {
        var admin = await AdminAsync();
        var (client, mitglied) = await MitgliedAsync("abwesend");
        var jetzt = DateTimeOffset.UtcNow;

        var abw = await (await client.SendenAsync($"{Org}/ich/abwesenheiten", new AbwesenheitSpeichernAnfrage("abwesend", jetzt.AddMinutes(-5), jetzt.AddDays(3), "Ferien", null))).LesenAsync<AbwesenheitDto>();
        Assert.Empty(abw.Mandanten);

        var meine = await (await client.HolenAsync($"{Org}/ich/verfuegbarkeit")).LesenAsync<MeineVerfuegbarkeitDto>();
        Assert.False(meine.Stand.Einsatzfaehig);
        Assert.Equal("abwesend", meine.Stand.Grund);

        // Die Verwaltung sieht die Abwesenheit, darf sie aber nicht ändern: Sie gilt in allen Organisationen der Person.
        var alle = await (await admin.HolenAsync($"{Org}/verfuegbarkeit")).LesenAsync<VerfuegbarkeitDto>();
        Assert.False(Assert.Single(alle.Abwesenheiten, a => a.Id == abw.Id).Aenderbar);
        Assert.False(Assert.Single(alle.Staende, s => s.KontoId == mitglied.KontoId).Einsatzfaehig);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await admin.ErsetzenAsync($"{Org}/personen/{mitglied.KontoId}/abwesenheiten/{abw.Id}", new AbwesenheitSpeichernAnfrage("abwesend", jetzt, null, null, null))).StatusCode);

        // Ohne Recht keine Übersicht
        Assert.Equal(HttpStatusCode.Forbidden, (await client.HolenAsync($"{Org}/verfuegbarkeit")).StatusCode);

        (await client.SendenAsync($"{Org}/ich/abwesenheiten/{abw.Id}/beenden", new { })).EnsureSuccessStatusCode();
        meine = await (await client.HolenAsync($"{Org}/ich/verfuegbarkeit")).LesenAsync<MeineVerfuegbarkeitDto>();
        Assert.True(meine.Stand.Einsatzfaehig);
    }

    [Fact]
    public async Task Verwaltung_erfasst_Abwesenheit_nur_fuer_die_eigene_Organisation()
    {
        var admin = await AdminAsync();
        var (_, mitglied) = await MitgliedAsync("vonverwaltung");

        var abw = await (await admin.SendenAsync($"{Org}/personen/{mitglied.KontoId}/abwesenheiten",
            new AbwesenheitSpeichernAnfrage("ausgesetzt", DateTimeOffset.UtcNow.AddMinutes(-1), null, null, null))).LesenAsync<AbwesenheitDto>();

        Assert.True(abw.Aenderbar);
        Assert.Single(abw.Mandanten);
        var kalender = await (await admin.HolenAsync($"{Org}/kalender?von={DateTime.UtcNow:yyyy-MM-dd}&bis={DateTime.UtcNow.AddDays(7):yyyy-MM-dd}&alle=true")).LesenAsync<List<KalenderEintragDto>>();
        Assert.Contains(kalender, k => k.Art == "abwesenheit" && k.KontoId == mitglied.KontoId);
    }

    [Fact]
    public async Task Regel_ausserhalb_der_Einsatzzeit()
    {
        var (client, _) = await MitgliedAsync("regel");

        // Einsatzzeit nur morgen: heute ausserhalb (Wochentage: Montag = 1 … Sonntag = 64)
        var heute = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich")).DayOfWeek;
        var morgen = 1 << (int)heute;
        var regel = await (await client.SendenAsync($"{Org}/ich/regeln", new RegelSpeichernAnfrage("einsatzzeit", morgen, null, null, null, null))).LesenAsync<RegelDto>();
        Assert.Null(regel.Von);

        var meine = await (await client.HolenAsync($"{Org}/ich/verfuegbarkeit")).LesenAsync<MeineVerfuegbarkeitDto>();
        Assert.Equal("ausserhalb_einsatzzeit", meine.Stand.Grund);
        Assert.NotNull(meine.Stand.Bis);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendenAsync($"{Org}/ich/regeln", new RegelSpeichernAnfrage("einsatzzeit", 0, null, null, null, null))).StatusCode);
    }

    [Fact]
    public async Task Ausbildung_erfassen_und_Stand_in_der_Uebersicht()
    {
        var admin = await AdminAsync();
        var (client, mitglied) = await MitgliedAsync("ausbildung");
        var pflicht = await (await admin.SendenAsync($"{Org}/faehigkeiten", Faehigkeit("Rettungsschwimmen"))).LesenAsync<FaehigkeitDto>();
        var selbst = await (await admin.SendenAsync($"{Org}/faehigkeiten", Faehigkeit("Knoten", "unbegrenzt", 0, "nein", selbst: true))).LesenAsync<FaehigkeitDto>();

        var vorher = await (await client.HolenAsync($"{Org}/ich/ausbildung")).LesenAsync<MeineAusbildungDto>();
        Assert.Equal("fehlt", Assert.Single(vorher.Person.Staende, s => s.FaehigkeitId == pflicht.Id).Stand);

        // Selbst erfassen nur, wo die Fähigkeit es erlaubt
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendenAsync($"{Org}/ich/ausbildung", new AusbildungErfassenAnfrage(pflicht.Id, DateOnly.FromDateTime(DateTime.UtcNow), null))).StatusCode);
        (await client.SendenAsync($"{Org}/ich/ausbildung", new AusbildungErfassenAnfrage(selbst.Id, DateOnly.FromDateTime(DateTime.UtcNow), null))).EnsureSuccessStatusCode();

        var alt = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-13);
        (await admin.SendenAsync($"{Org}/personen/{mitglied.KontoId}/ausbildung", new AusbildungErfassenAnfrage(pflicht.Id, alt, "Kurs"))).EnsureSuccessStatusCode();

        var uebersicht = await (await admin.HolenAsync($"{Org}/ausbildung")).LesenAsync<AusbildungUebersichtDto>();
        var person = Assert.Single(uebersicht.Personen, p => p.KontoId == mitglied.KontoId);
        Assert.Equal("abgelaufen", Assert.Single(person.Staende, s => s.FaehigkeitId == pflicht.Id).Stand);
        Assert.Equal("gueltig", Assert.Single(person.Staende, s => s.FaehigkeitId == selbst.Id).Stand);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.HolenAsync($"{Org}/ausbildung")).StatusCode);

        // Mit erfassten Ausbildungen wird die Fähigkeit nur deaktiviert (die Administration hat «Endgültig löschen»)
        var entfernt = await (await admin.DeleteAsync(Konten.U($"{Org}/faehigkeiten/{pflicht.Id}"), Ct)).LesenAsync<EntferntDto>();
        Assert.Equal("geloescht", entfernt.Ergebnis);
    }

    [Fact]
    public async Task Faehigkeit_mit_Ausbildungen_wird_ohne_Loeschrecht_deaktiviert()
    {
        var admin = await AdminAsync();
        var rolle = await RolleAsync("Ausbildung", Rechte.AusbildungVerwalten);
        var (client, mitglied) = await MitgliedAsync("ausbilder", rolle.Id);
        var f = await (await client.SendenAsync($"{Org}/faehigkeiten", Faehigkeit("Seiltechnik"))).LesenAsync<FaehigkeitDto>();
        (await client.SendenAsync($"{Org}/personen/{mitglied.KontoId}/ausbildung", new AusbildungErfassenAnfrage(f.Id, DateOnly.FromDateTime(DateTime.UtcNow), null))).EnsureSuccessStatusCode();

        var entfernt = await (await client.DeleteAsync(Konten.U($"{Org}/faehigkeiten/{f.Id}"), Ct)).LesenAsync<EntferntDto>();

        Assert.Equal("deaktiviert", entfernt.Ergebnis);
        var liste = await (await admin.HolenAsync($"{Org}/faehigkeiten")).LesenAsync<List<FaehigkeitDto>>();
        Assert.False(Assert.Single(liste, x => x.Id == f.Id).Aktiv);
    }

    [Fact]
    public async Task Deaktivierte_Person_verliert_den_Zugriff_und_erhaelt_ihn_zurueck()
    {
        var admin = await AdminAsync();
        var (client, mitglied) = await MitgliedAsync("deaktiviert");
        Assert.Equal(HttpStatusCode.OK, (await client.HolenAsync($"{Org}/gruppen")).StatusCode);

        (await admin.SendenAsync($"{Org}/mitglieder/{mitglied.KontoId}/deaktivieren", new { })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.HolenAsync($"{Org}/gruppen")).StatusCode);

        (await admin.SendenAsync($"{Org}/mitglieder/{mitglied.KontoId}/reaktivieren", new { })).EnsureSuccessStatusCode();
        var wieder = api.Mit(await _client.AnmeldenAsync("deaktiviert", "Eigenes-deaktiviert-2026!"));
        Assert.Equal(HttpStatusCode.OK, (await wieder.HolenAsync($"{Org}/gruppen")).StatusCode);

        var log = await (await admin.HolenAsync($"{Org}/applog?suche=deaktiviert")).LesenAsync<ApplogDto>();
        Assert.Contains(log.Eintraege, e => e.Bereich == "benutzer" && e.Text.Contains("deaktiviert", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Niemand_deaktiviert_sich_selbst()
    {
        var admin = await AdminAsync();
        var ich = await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/mitglieder/{ich.Id}/deaktivieren", new { })).StatusCode);
    }

    [Fact]
    public async Task Person_ohne_Anmeldung_wird_mit_Konto_geloescht()
    {
        var admin = await AdminAsync();
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage("nie", "Nie Angemeldet", null, "Vorlaeufig-2026!", []))).LesenAsync<MitgliedDto>();

        var ergebnis = await (await admin.DeleteAsync(Konten.U($"{Org}/mitglieder/{mitglied.KontoId}"), Ct)).LesenAsync<MitgliedEntferntDto>();

        Assert.True(ergebnis.KontoGeloescht);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.AnmeldenRohAsync("nie", "Vorlaeufig-2026!")).StatusCode);
    }

    [Fact]
    public async Task Angemeldete_Person_loescht_nur_wer_endgueltig_loeschen_darf()
    {
        var rolle = await RolleAsync("Benutzer", Rechte.BenutzerVerwalten);
        var (verwaltung, _) = await MitgliedAsync("benutzerverwaltung", rolle.Id);
        var (_, ziel) = await MitgliedAsync("zuloeschen");

        Assert.Equal(HttpStatusCode.Forbidden, (await verwaltung.DeleteAsync(Konten.U($"{Org}/mitglieder/{ziel.KontoId}"), Ct)).StatusCode);
        var ergebnis = await (await (await AdminAsync()).DeleteAsync(Konten.U($"{Org}/mitglieder/{ziel.KontoId}"), Ct)).LesenAsync<MitgliedEntferntDto>();
        Assert.True(ergebnis.KontoGeloescht);
    }

    [Fact]
    public async Task Profil_Sprache_Einheit_und_Geraete()
    {
        var (client, _) = await MitgliedAsync("profil");

        (await client.ErsetzenAsync("/api/konto/profil", new ProfilAnfrage("Profil Person", "profil@example.ch", "fr", "kmh"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.ErsetzenAsync("/api/konto/profil", new ProfilAnfrage("Profil Person", null, "xx", null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.ErsetzenAsync("/api/konto/profilbild", new ProfilbildAnfrage("data:image/svg+xml;base64,PHN2Zz48L3N2Zz4="))).StatusCode);

        var ich = await (await client.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>();
        Assert.Equal("fr", ich.Sprache);
        Assert.Equal("kmh", ich.Geschwindigkeit);

        // Zweites Gerät anmelden und wieder abmelden
        var zweites = api.Mit(await _client.AnmeldenAsync("profil", "Eigenes-profil-2026!"));
        var sitzungen = await (await client.HolenAsync("/api/konto/sitzungen")).LesenAsync<List<SitzungDto>>();
        Assert.Single(sitzungen, s => s.Aktuell);
        foreach (var fremd in sitzungen.Where(s => !s.Aktuell))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(Konten.U($"/api/konto/sitzungen/{fremd.Id}"), Ct)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await client.HolenAsync("/api/konto/ich")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await zweites.HolenAsync("/api/konto/ich")).StatusCode);
    }

    [Fact]
    public async Task Einstellungen_lesen_alle_aendern_nur_mit_Recht()
    {
        var admin = await AdminAsync();
        var (client, _) = await MitgliedAsync("einstellungen");

        var neu = await (await admin.ErsetzenAsync($"{Org}/einstellungen", new EinstellungenDto("it", "beide", 60))).LesenAsync<EinstellungenDto>();
        Assert.Equal("it", neu.Vorgabesprache);

        Assert.Equal("beide", (await (await client.HolenAsync($"{Org}/einstellungen")).LesenAsync<EinstellungenDto>()).Geschwindigkeit);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.ErsetzenAsync($"{Org}/einstellungen", neu)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/einstellungen", new EinstellungenDto("de", "ms", 0))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.HolenAsync($"{Org}/applog")).StatusCode);
    }

    [Fact]
    public async Task Rechtliches_einstellen_und_ohne_Anmeldung_lesen()
    {
        var admin = await AdminAsync();
        var daten = new RechtlichesDto("SLRG Muster", "Seeweg 1", "info@example.ch", "Vorstand", "datenschutz@example.ch", "Schweiz", null, "Zusatz", "data:image/png;base64,iVBORw0KGgo=");
        var gespeichert = await (await admin.ErsetzenAsync($"{Org}/verwaltung/rechtliches", daten)).LesenAsync<RechtlichesDto>();
        Assert.Equal("SLRG Muster", gespeichert.Name);

        // RC-05: Logo nur als Bild
        var falsch = await admin.ErsetzenAsync($"{Org}/verwaltung/rechtliches", daten with { Logo = "javascript:alert(1)" });
        Assert.Equal(HttpStatusCode.BadRequest, falsch.StatusCode);

        // RC-01: ohne Anmeldung, mit Datenquellen gemäss Einstellungen (RC-03)
        var seite = await (await _client.HolenAsync($"{Org}/rechtliches")).LesenAsync<RechtlicheSeiteDto>();
        Assert.Equal("datenschutz@example.ch", seite.Angaben.Datenschutzkontakt);
        Assert.Contains(seite.Quellen, q => q.Bereich == "geodaten" && q.Name == "OpenStreetMap");
        Assert.Contains(seite.Quellen, q => q.Bereich == "karte");
        Assert.NotNull(seite.Geaendert);

        // Verwaltung nur mit dem Recht «legal»
        var (mitglied, _) = await MitgliedAsync("rechtlich");
        Assert.Equal(HttpStatusCode.Forbidden, (await mitglied.HolenAsync($"{Org}/verwaltung/rechtliches")).StatusCode);
    }

    [Fact]
    public async Task Datenschutzauszug_und_Datenexport_mit_Verlauf()
    {
        var admin = await AdminAsync();
        var (mitglied, person) = await MitgliedAsync("auskunft");

        // RC-07: Auszug als ZIP mit Konto, Mitgliedschaft und Sitzungen, ohne Geheimnisse
        var zip = await admin.SendenAsync<object?>($"{Org}/verwaltung/datenschutz/personen/{person.KontoId}/auszug?format=zip", null);
        zip.EnsureSuccessStatusCode();
        Assert.Equal("application/zip", zip.Content.Headers.ContentType?.MediaType);
        var eintraege = Entpacken(await zip.Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains("uebersicht.json", eintraege.Keys);
        Assert.Contains("standorte.geojson", eintraege.Keys);
        Assert.Contains("auskunft", eintraege["Identitaet/Konten.json"], StringComparison.Ordinal);
        Assert.Contains("Identitaet/Sitzungen.csv", eintraege.Keys);
        Assert.DoesNotContain(SwiftwaterApi.Admin, eintraege["Identitaet/Konten.json"], StringComparison.Ordinal);
        KeineGeheimnisse(eintraege);

        // als PDF
        var pdf = await admin.SendenAsync<object?>($"{Org}/verwaltung/datenschutz/personen/{person.KontoId}/auszug?format=pdf", null);
        pdf.EnsureSuccessStatusCode();
        var bytes = await pdf.Content.ReadAsByteArrayAsync(Ct);
        using (var dokument = UglyToad.PdfPig.PdfDocument.Open(bytes))
        {
            var text = string.Concat(dokument.GetPages().Select(s => s.Text));
            Assert.Contains("Datenschutzauszug", text, StringComparison.Ordinal);
            Assert.Contains("auskunft", text, StringComparison.Ordinal);
        }

        // Unbekannte Person und falsches Format
        Assert.Equal(HttpStatusCode.NotFound, (await admin.SendenAsync<object?>($"{Org}/verwaltung/datenschutz/personen/{Guid.NewGuid()}/auszug?format=pdf", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync<object?>($"{Org}/verwaltung/datenschutz/personen/{person.KontoId}/auszug?format=doc", null)).StatusCode);

        // RC-08: Export der Organisation mit allen Personen, ohne Geheimnisse
        var export = await admin.SendenAsync<object?>($"{Org}/verwaltung/datenschutz/export?format=zip&dateien=true", null);
        export.EnsureSuccessStatusCode();
        var alles = Entpacken(await export.Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains(SwiftwaterApi.Admin, alles["Identitaet/Konten.json"], StringComparison.Ordinal);
        Assert.Contains("Organisation/Rechtliches.csv", alles.Keys);
        KeineGeheimnisse(alles);
        (await admin.SendenAsync<object?>($"{Org}/verwaltung/datenschutz/export?format=pdf", null)).EnsureSuccessStatusCode();

        // RC-09: Verlauf, neueste zuerst
        var verlauf = await (await admin.HolenAsync($"{Org}/verwaltung/datenschutz/verlauf")).LesenAsync<List<DatenschutzauszugDto>>();
        Assert.Equal("organisation", verlauf[0].Art);
        Assert.Equal("pdf", verlauf[0].Format);
        Assert.Contains(verlauf, v => v.Art == "person" && v.Betroffen == person.KontoId && v.BetroffenName == "auskunft" && v.Format == "zip");
        Assert.True(verlauf[1].Dateien);

        // Nur mit den eigenen Rechten
        Assert.Equal(HttpStatusCode.Forbidden, (await mitglied.SendenAsync<object?>($"{Org}/verwaltung/datenschutz/export?format=zip", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await mitglied.SendenAsync<object?>($"{Org}/verwaltung/datenschutz/personen/{person.KontoId}/auszug?format=pdf", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await mitglied.HolenAsync($"{Org}/verwaltung/datenschutz/verlauf")).StatusCode);
    }

    private static Dictionary<string, string> Entpacken(byte[] zip)
    {
        using var archiv = new System.IO.Compression.ZipArchive(new MemoryStream(zip));
        return archiv.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var r = new StreamReader(e.Open());
            return r.ReadToEnd();
        });
    }

    private static void KeineGeheimnisse(Dictionary<string, string> eintraege)
    {
        foreach (var (name, inhalt) in eintraege.Where(e => !e.Key.StartsWith("dateien/", StringComparison.Ordinal)))
        {
            foreach (var geheim in new[] { "PasswortHash", "TotpSchluessel", "TokenHash", "MedienGeheimnis", "VapidSchluessel", "$2a$", "$2b$" })
            {
                Assert.False(inhalt.Contains(geheim, StringComparison.Ordinal), $"{name} enthält {geheim}");
            }
        }
    }
}
