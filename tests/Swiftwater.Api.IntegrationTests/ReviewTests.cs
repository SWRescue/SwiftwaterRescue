using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Sicherheit.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 9f: After Action Review (LO-11, LO-13 bis LO-15) über die API mit SQL Server.</summary>
public sealed class ReviewTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;

    /// <summary>Ein Pixel als PNG.</summary>
    private const string Png = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, Guid KontoId)> MitgliedAsync(HttpClient admin, string name)
    {
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage(name, name, null, "Vorlaeufig-2026!", null))).LesenAsync<MitgliedDto>();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(name, "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-" + name + "-2026!"))).EnsureSuccessStatusCode();
        return (api.Mit(await _client.AnmeldenAsync(name, "Eigenes-" + name + "-2026!")), mitglied.KontoId);
    }

    private static async Task<Guid> EinsatzAsync(HttpClient admin, Guid gruppe, IEnumerable<HttpClient> teilnehmende, string meldung, bool beenden = true)
    {
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator");
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ.Id, meldung, null, [gruppe], null, false, null, true))).LesenAsync<EinsatzKurzDto>();
        foreach (var t in teilnehmende)
        {
            (await t.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option.Id, true))).EnsureSuccessStatusCode();
        }

        if (beenden)
        {
            (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).EnsureSuccessStatusCode();
        }

        return einsatz.Id;
    }

    private static async Task<byte[]> BytesAsync(HttpResponseMessage antwort)
    {
        antwort.EnsureSuccessStatusCode();
        return await antwort.Content.ReadAsByteArrayAsync(Ct);
    }

    [Fact]
    public async Task Erfassen_freigeben_herunterladen_und_sichern()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var adminId = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;
        var (person, personId) = await MitgliedAsync(admin, "Rita Review");
        var gruppe = await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Review", null, false, true, [adminId, personId]))).LesenAsync<GruppeDto>();

        // LO-13: Einrichtung mit den klassischen Fragen; neue Felder erhalten eine neue Kennung
        var einrichtung = await (await admin.HolenAsync($"{Org}/verwaltung/review-einrichtung")).LesenAsync<RevieweinrichtungDto>();
        Assert.Equal(13, einrichtung.Felder.Count);
        Assert.Equal(["docx:rel", "pdf:rel"], einrichtung.Downloads);
        Assert.DoesNotContain("log", einrichtung.Abschnitte);
        List<ReviewfeldDto> felder = [.. einrichtung.Felder, new ReviewfeldDto(null, "select", "Wetter", null, ["sonnig", "Regen"]), new ReviewfeldDto(null, "check", "Debriefing gemacht", null, null)];
        einrichtung = await (await admin.ErsetzenAsync($"{Org}/verwaltung/review-einrichtung", einrichtung with { Felder = felder, Organisation = "Wasserrettung Test", Logo = Png, Abschnitte = [.. einrichtung.Abschnitte, "log"] })).LesenAsync<RevieweinrichtungDto>();
        Assert.Equal("f14", einrichtung.Felder[13].Id);
        Assert.Equal("f15", einrichtung.Felder[14].Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/review-einrichtung", einrichtung with { Felder = [new ReviewfeldDto("f99", "text", "x", null, null)] })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/review-einrichtung", einrichtung with { Felder = [new ReviewfeldDto(null, "select", "leer", null, [])] })).StatusCode);

        // Erst nach dem Ende
        var laufend = await EinsatzAsync(admin, gruppe.Id, [admin], "Laufender Einsatz", beenden: false);
        var antwort = await admin.HolenAsync($"{Org}/verwaltung/reviews/{laufend}");
        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Equal("review.einsatz_laeuft", await antwort.CodeAsync());
        (await admin.SendenAsync($"{Org}/einsaetze/{laufend}/beenden", new { })).EnsureSuccessStatusCode();

        var einsatz = await EinsatzAsync(admin, gruppe.Id, [admin, person], "Person im Fluss, gemeldet von Rita Review", beenden: false);
        Assert.Equal(HttpStatusCode.NoContent, (await person.SendenAsync($"{Org}/einsaetze/{einsatz}/wasserzeit/start", new WasserzeitAnfrage(null, "dry"))).StatusCode);
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz}/beenden", new { })).EnsureSuccessStatusCode();
        var review = await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}")).LesenAsync<ReviewDto>();
        Assert.False(review.Vorhanden);

        // LO-13: Wasserzeiten aus dem Modul Sicherheit, Ende mit dem Einsatzende
        var wt = Assert.Single(review.Tabellen, t => t.Abschnitt == "wt");
        var zeile = Assert.Single(wt.Zeilen);
        Assert.Equal("Rita Review", zeile[0].Text);
        Assert.Null(zeile[0].Person);
        Assert.Equal("sicherheit.schutz.dry", zeile[4].Text);
        Assert.Contains("wt", einrichtung.Abschnitte);
        Assert.True(review.DarfBearbeiten);
        Assert.Equal(2, review.Einsatzkraefte.Count);

        // Werte je Art geprüft
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/reviews/{einsatz}", new ReviewSpeichernDto(new Dictionary<string, string?> { ["f1"] = "gestern" }, false))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/reviews/{einsatz}", new ReviewSpeichernDto(new Dictionary<string, string?> { ["f14"] = "Schnee" }, false))).StatusCode);
        review = await (await admin.ErsetzenAsync($"{Org}/verwaltung/reviews/{einsatz}", new ReviewSpeichernDto(
            new Dictionary<string, string?> { ["f1"] = "2026-12-01", ["f2"] = "Rita Review", ["f7"] = "Erst gesucht, dann gefunden.", ["f14"] = "Regen", ["f15"] = "1" }, false))).LesenAsync<ReviewDto>();
        Assert.True(review.Vorhanden);
        Assert.Equal(0, review.Status);
        Assert.Equal("Regen", review.Werte["f14"]);

        // Bilder: im Bildfeld und als Marke im Text
        var bild = await (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/bilder", new ReviewbildNeuDto("f13", Png, "Fundort"))).LesenAsync<ReviewbildDto>();
        var imText = await (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/bilder", new ReviewbildNeuDto("f7", Png, null))).LesenAsync<ReviewbildDto>();
        Assert.Equal(1, bild.Breite);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/bilder", new ReviewbildNeuDto("f2", Png, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/bilder", new ReviewbildNeuDto("f13", "data:image/png;base64,AAAA", null))).StatusCode);
        (await admin.ErsetzenAsync($"{Org}/verwaltung/reviews/{einsatz}", new ReviewSpeichernDto(
            new Dictionary<string, string?> { ["f1"] = "2026-12-01", ["f7"] = $"Vorher\n[Bild {imText.Id}]\nNachher", ["f14"] = "Regen", ["f15"] = "1" }, false))).EnsureSuccessStatusCode();
        (await admin.ErsetzenAsync($"{Org}/verwaltung/reviews/{einsatz}/bilder/{bild.Id}", new ReviewbildBeschriftungDto("Fundort am Ufer"))).EnsureSuccessStatusCode();
        var inhalt = await BytesAsync(await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/bilder/{bild.Id}"));
        Assert.Equal(0x89, inhalt[0]);

        // Nur erlaubte Dokumente: standardmässig erst freigegeben
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/dokument?format=pdf")).StatusCode);

        // Freigeben schliesst ab
        review = await (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/status", new ReviewStatusDto(1))).LesenAsync<ReviewDto>();
        Assert.Equal(1, review.Status);
        Assert.NotNull(review.Freigegeben);
        Assert.False(review.DarfBearbeiten);
        antwort = await admin.ErsetzenAsync($"{Org}/verwaltung/reviews/{einsatz}", new ReviewSpeichernDto(new Dictionary<string, string?>(), false));
        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Equal("review.freigegeben", await antwort.CodeAsync());

        var pdf = await BytesAsync(await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/dokument?format=pdf&sprache=fr"));
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        var docx = await BytesAsync(await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/dokument?format=docx&anonym=true"));
        using (var zip = new ZipArchive(new MemoryStream(docx)))
        {
            using var leser = new StreamReader(zip.GetEntry("word/document.xml")!.Open());
            var xml = await leser.ReadToEndAsync(Ct);
            Assert.Contains("Nachher", xml, StringComparison.Ordinal);
            Assert.Contains("Einsatzkraft", xml, StringComparison.Ordinal);
            Assert.DoesNotContain("Rita Review</w:t></w:r></w:p></w:tc>", xml, StringComparison.Ordinal);
            Assert.Equal(3, zip.Entries.Count(e => e.FullName.StartsWith("word/media/", StringComparison.Ordinal)));
        }

        // Statistik zeigt den Zustand
        var statistik = await (await admin.HolenAsync($"{Org}/verwaltung/statistik/einsaetze")).LesenAsync<EinsatzstatistikDto>();
        Assert.Equal("rel", statistik.Einsaetze.Single(e => e.Id == einsatz).Review);
        Assert.Equal("keins", statistik.Einsaetze.Single(e => e.Id == laufend).Review);

        // LO-12: Meine Einsätze mit freigegebenem Review, anonym ausser der eigenen Person
        (await admin.PutAsJsonAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("anonym", ["log", "aar", "aar_pdf"]), Ct)).EnsureSuccessStatusCode();
        var meine = await (await person.HolenAsync($"{Org}/meine/einsaetze")).LesenAsync<MeineEinsaetzeDto>();
        Assert.True(meine.Einsaetze.Single(e => e.Id == einsatz).ReviewFreigegeben);
        Assert.False(meine.Einsaetze.Single(e => e.Id == einsatz).ReviewGesichert);
        var mein = await (await person.HolenAsync($"{Org}/meine/einsaetze/{einsatz}/review")).LesenAsync<MeinReviewPruefung>();
        Assert.Contains(mein.Einsatzkraefte, p => p.Name == "Rita Review");
        Assert.Contains(mein.Einsatzkraefte, p => p.Name.StartsWith("Einsatzkraft", StringComparison.Ordinal));
        Assert.Equal("%PDF", Encoding.ASCII.GetString(await BytesAsync(await person.HolenAsync($"{Org}/meine/einsaetze/{einsatz}/review/dokument?format=pdf")), 0, 4));
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/meine/einsaetze/{einsatz}/review/dokument?format=docx")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await person.HolenAsync($"{Org}/meine/einsaetze/{laufend}/review")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}")).StatusCode);

        // LO-11: Vor der ersten Stufe wird das freigegebene Review gesichert; danach nur noch als PDF
        var ergebnis = await (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([einsatz], ["anzeige"]))).LesenAsync<AnonymisierungsergebnisDto>();
        Assert.Empty(ergebnis.Fehler);
        antwort = await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}");
        Assert.Equal("review.gesichert", await antwort.CodeAsync());
        Assert.Equal("%PDF", Encoding.ASCII.GetString(await BytesAsync(await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/gesichert")), 0, 4));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/bilder/{bild.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await person.HolenAsync($"{Org}/meine/einsaetze/{einsatz}/review")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/meine/einsaetze/{einsatz}/review/gesichert")).StatusCode);
        statistik = await (await admin.HolenAsync($"{Org}/verwaltung/statistik/einsaetze")).LesenAsync<EinsatzstatistikDto>();
        Assert.Equal("gesichert", statistik.Einsaetze.Single(e => e.Id == einsatz).Review);

        // LO-14: mit dem Recht auch unter «Meine Einsätze»; nach dem Aufheben der Anzeige bleibt es gesichert
        (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/aufheben", new AnzeigeAufhebenDto([einsatz]))).EnsureSuccessStatusCode();
        meine = await (await admin.HolenAsync($"{Org}/meine/einsaetze")).LesenAsync<MeineEinsaetzeDto>();
        Assert.True(meine.Einsaetze.Single(e => e.Id == einsatz).ReviewGesichert);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(await BytesAsync(await admin.HolenAsync($"{Org}/meine/einsaetze/{einsatz}/review/gesichert")), 0, 4));
        Assert.Equal("review.gesichert", await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}")).CodeAsync());

        // LO-15: nicht freigegeben und anonymisiert → kein Review mehr; Aufheben der Anzeige gibt es wieder frei
        (await admin.SendenAsync($"{Org}/verwaltung/reviews/{laufend}/status", new ReviewStatusDto(2))).EnsureSuccessStatusCode();
        (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([laufend], ["anzeige"]))).EnsureSuccessStatusCode();
        Assert.Equal("review.gesperrt", await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{laufend}")).CodeAsync());
        statistik = await (await admin.HolenAsync($"{Org}/verwaltung/statistik/einsaetze")).LesenAsync<EinsatzstatistikDto>();
        Assert.Equal("gesperrt", statistik.Einsaetze.Single(e => e.Id == laufend).Review);
        (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/aufheben", new AnzeigeAufhebenDto([laufend]))).EnsureSuccessStatusCode();
        review = await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{laufend}")).LesenAsync<ReviewDto>();
        Assert.Equal(2, review.Status);

        (await admin.PutAsJsonAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("anonym", ["log", "replay", "aar", "aar_word", "aar_pdf"]), Ct)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Rechte()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var (person, _) = await MitgliedAsync(admin, "ohnereview1");
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/verwaltung/review-einrichtung")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/verwaltung/statistik/einsaetze")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/verwaltung/reviews/{Guid.NewGuid()}/gesichert")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.HolenAsync($"{Org}/verwaltung/reviews/{Guid.NewGuid()}")).StatusCode);
    }

    /// <summary>Nur die Felder, die der Test liest.</summary>
    private sealed record MeinReviewPruefung(IReadOnlyList<ReviewpersonDto> Einsatzkraefte);
}
