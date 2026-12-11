using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 9h: Einsatzarchiv (LO-22) über die API mit SQL Server.</summary>
public sealed class EinsatzarchivTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Archiv_aktuell_anonym_und_aus_der_Sicherung()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var adminId = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage("Carla Archiv", "Carla Archiv", null, "Vorlaeufig-2026!", null))).LesenAsync<MitgliedDto>();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync("Carla Archiv", "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-Carla-2026!"))).EnsureSuccessStatusCode();
        var person = api.Mit(await _client.AnmeldenAsync("Carla Archiv", "Eigenes-Carla-2026!"));

        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator");
        var gruppe = await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Archiv", null, false, true, [adminId, mitglied.KontoId]))).LesenAsync<GruppeDto>();
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ.Id, "Carla Archiv meldet Person", null, [gruppe.Id], null, false, null, true))).LesenAsync<EinsatzKurzDto>();
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option.Id, true))).EnsureSuccessStatusCode();
        (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option.Id, true))).EnsureSuccessStatusCode();
        (await person.SendenAsync($"{Org}/standort", new StandortAnfrage(46.95, 7.44, 10, true))).EnsureSuccessStatusCode();
        (await person.SendenAsync($"{Org}/standort", new StandortAnfrage(46.96, 7.45, 10, true))).EnsureSuccessStatusCode();
        (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/nachrichten", new NachrichtAnfrage("Gruss von Carla Archiv", [adminId], null, null))).EnsureSuccessStatusCode();
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/rettlinge", new RettlingAnfrage("Hans Muster", "rote Jacke"))).EnsureSuccessStatusCode();

        // Nur beendete Einsätze
        var laufend = await admin.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv?quelle=aktuell", null);
        Assert.Equal(HttpStatusCode.Conflict, laufend.StatusCode);
        Assert.Contains("archiv.nicht_beendet", await laufend.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).EnsureSuccessStatusCode();

        var info = await (await admin.HolenAsync($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv")).LesenAsync<EinsatzarchivInfoDto>();
        Assert.False(info.Anonymisiert);
        Assert.Null(info.Sicherung);

        // Aktueller Stand mit Namen
        var antwort = await admin.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv?quelle=aktuell&sprache=de", null);
        antwort.EnsureSuccessStatusCode();
        Assert.StartsWith("Einsatzarchiv_", antwort.Content.Headers.ContentDisposition!.FileNameStar ?? antwort.Content.Headers.ContentDisposition.FileName, StringComparison.Ordinal);
        var archiv = Entpacken(await antwort.Content.ReadAsByteArrayAsync(Ct));
        foreach (var datei in new[] { "beschreibung.json", "pruefsummen.sha256", "dokumente/einsatzlog.pdf", "dokumente/einsatzlog.csv", "dokumente/nachrichten.pdf", "dokumente/nachrichten.csv", "standorte/standorte.geojson", "standorte/standorte.gpx" })
        {
            Assert.Contains(datei, archiv.Keys);
        }

        var beschreibung = JsonDocument.Parse(archiv["beschreibung.json"]).RootElement;
        Assert.Equal("aktuell", beschreibung.GetProperty("quelle").GetString());
        Assert.False(beschreibung.GetProperty("anonym").GetBoolean());
        Assert.Contains("Carla Archiv", Text(archiv["dokumente/nachrichten.csv"]), StringComparison.Ordinal);
        Assert.Contains("Hans Muster", Text(archiv["daten/Einsatz/Rettlinge.json"]), StringComparison.Ordinal);
        Assert.Contains("<trkpt", Text(archiv["standorte/standorte.gpx"]), StringComparison.Ordinal);
        Assert.Contains("Carla Archiv", Text(archiv["daten/Identitaet/Konten.json"]), StringComparison.Ordinal);
        Assert.Contains(archiv.Keys, k => k.StartsWith("daten/Konfiguration/", StringComparison.Ordinal));
        Assert.Contains(archiv.Keys, k => k.StartsWith("daten/", StringComparison.Ordinal) && k.EndsWith(".csv", StringComparison.Ordinal));
        var pruefsummen = Text(archiv["pruefsummen.sha256"]);
        Assert.Contains("  dokumente/einsatzlog.pdf", pruefsummen, StringComparison.Ordinal);
        Assert.Equal(
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(archiv["dokumente/einsatzlog.csv"])),
            pruefsummen.Split('\n').Single(z => z.EndsWith("  dokumente/einsatzlog.csv", StringComparison.Ordinal)).Split(' ')[0]);

        // Anonym: keine Namen und Beschreibungen in den lesbaren Dateien
        archiv = Entpacken(await (await admin.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv?quelle=aktuell&anonym=true", null)).Content.ReadAsByteArrayAsync(Ct));
        Assert.True(JsonDocument.Parse(archiv["beschreibung.json"]).RootElement.GetProperty("anonym").GetBoolean());
        Assert.DoesNotContain(archiv.Keys, k => k.StartsWith("daten/Identitaet/", StringComparison.Ordinal));
        foreach (var (name, inhalt) in archiv.Where(e => !e.Key.EndsWith(".pdf", StringComparison.Ordinal)))
        {
            var text = Text(inhalt);
            Assert.False(text.Contains("Carla", StringComparison.Ordinal), $"{name} enthält einen Namen");
            Assert.False(text.Contains("rote Jacke", StringComparison.Ordinal), $"{name} enthält eine Beschreibung");
            Assert.False(text.Contains(mitglied.KontoId.ToString(), StringComparison.OrdinalIgnoreCase), $"{name} enthält eine Konto-Kennung");
        }

        // Ohne Sicherung gibt es keine Quelle «sicherung»; unbekannte Quellen sind ungültig
        Assert.Equal(HttpStatusCode.NotFound, (await admin.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv?quelle=sicherung", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv?quelle=x", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{Guid.NewGuid()}/archiv?quelle=aktuell", null)).StatusCode);

        // Nach dem Anonymisieren: aktueller Stand nur anonym, die Sicherung mit Namen
        (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([einsatz.Id], ["freitexte"]))).EnsureSuccessStatusCode();
        info = await (await admin.HolenAsync($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv")).LesenAsync<EinsatzarchivInfoDto>();
        Assert.True(info.Anonymisiert);
        Assert.NotNull(info.Sicherung);

        archiv = Entpacken(await (await admin.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv?quelle=aktuell", null)).Content.ReadAsByteArrayAsync(Ct));
        Assert.True(JsonDocument.Parse(archiv["beschreibung.json"]).RootElement.GetProperty("anonym").GetBoolean());

        archiv = Entpacken(await (await admin.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv?quelle=sicherung", null)).Content.ReadAsByteArrayAsync(Ct));
        beschreibung = JsonDocument.Parse(archiv["beschreibung.json"]).RootElement;
        Assert.Equal("sicherung", beschreibung.GetProperty("quelle").GetString());
        Assert.False(beschreibung.GetProperty("anonym").GetBoolean());
        Assert.Contains("Hans Muster", Text(archiv["daten/Einsatz/Rettlinge.json"]), StringComparison.Ordinal);

        // Nur mit dem Recht «archive»
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.SendenAsync<object?>($"{Org}/verwaltung/einsaetze/{einsatz.Id}/archiv?quelle=aktuell", null)).StatusCode);
    }

    private static string Text(byte[] inhalt) => System.Text.Encoding.UTF8.GetString(inhalt);

    private static Dictionary<string, byte[]> Entpacken(byte[] zip)
    {
        using var archiv = new ZipArchive(new MemoryStream(zip));
        return archiv.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        });
    }
}
