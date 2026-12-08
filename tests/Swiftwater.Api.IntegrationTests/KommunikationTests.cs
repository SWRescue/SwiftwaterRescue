using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Kommunikation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 7: Funk, E-Mail-Alarm und Erreichbarkeit über die API mit SQL Server.</summary>
public sealed class KommunikationTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private static async Task<(Guid Einsatz, Guid Typ)> EinsatzMitLeitungAsync(HttpClient admin, string typname)
    {
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == typname).Id;
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Funk", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();
        return (einsatz.Id, typ);
    }

    private static ByteArrayContent Audio()
    {
        var inhalt = new ByteArrayContent([0x1A, 0x45, 0xDF, 0xA3, 1, 2, 3, 4]);
        inhalt.Headers.ContentType = new MediaTypeHeaderValue("audio/webm");
        return inhalt;
    }

    [Fact]
    public async Task Funk_Durchsage_und_Gastlink()
    {
        var admin = await AdminAsync();
        var (id, typ) = await EinsatzMitLeitungAsync(admin, "Einsatz");

        var funk = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/funk")).LesenAsync<FunkDto>();
        Assert.True(funk.An);
        Assert.True(funk.Leitung);
        Assert.False(funk.Konferenz);
        var alle = funk.Kanaele.Single(k => k.Name == "Alle");
        Assert.True(alle.Sprechen);

        var antwort = await admin.PostAsync(new Uri($"{Org}/einsaetze/{id}/funk/durchsagen?kanal={alle.Id}&dauerMs=2000", UriKind.Relative), Audio(), Ct);
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        var d = await antwort.LesenAsync<DurchsageDto>();
        Assert.True(d.Aufnahme);
        Assert.Equal(2000, d.DauerMs);

        var falsch = new ByteArrayContent([1]);
        falsch.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(new Uri($"{Org}/einsaetze/{id}/funk/durchsagen?kanal={alle.Id}&dauerMs=2000", UriKind.Relative), falsch, Ct)).StatusCode);

        var liste = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/funk/durchsagen")).LesenAsync<List<DurchsageDto>>();
        Assert.Equal(d.Id, Assert.Single(liste).Id);
        var audio = await admin.HolenAsync($"{Org}/einsaetze/{id}/funk/durchsagen/{d.Id}/audio");
        Assert.Equal("audio/webm", audio.Content.Headers.ContentType?.MediaType);
        Assert.Equal(8, (await audio.Content.ReadAsByteArrayAsync(Ct)).Length);

        // Ohne Medienserver keine Konferenz
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.SendenAsync($"{Org}/einsaetze/{id}/funk/konferenz/{alle.Id}", new { })).StatusCode);

        // Links für Externe sind beim Typ zuerst ausgeschaltet
        var gastAnfrage = new GastlinkAnfrage(alle.Id, "Feuerwehr", true);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.SendenAsync($"{Org}/einsaetze/{id}/funk/gaeste", gastAnfrage)).StatusCode);
        var v = await (await admin.HolenAsync($"{Org}/verwaltung/funk")).LesenAsync<FunkVerwaltungDto>();
        var funkTyp = v.Typen.Single(t => t.EinsatztypId == typ) with { Externe = true };
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/funk/typen/{typ}", funkTyp)).StatusCode);
        var link = await (await admin.SendenAsync($"{Org}/einsaetze/{id}/funk/gaeste", gastAnfrage)).LesenAsync<GastlinkNeuDto>();
        var gast = await (await _client.HolenAsync($"{Org}/gast/funk/{link.Token}")).LesenAsync<GastFunkDto>();
        Assert.Equal("Alle", gast.Kanal);
        Assert.True(gast.Sprechen);
        Assert.DoesNotContain(gast.Einsatzkraefte, n => n.Contains(SwiftwaterApi.Admin, StringComparison.OrdinalIgnoreCase));
        var gastAntwort = await _client.PostAsync(new Uri($"{Org}/gast/funk/{link.Token}/durchsagen?dauerMs=1500", UriKind.Relative), Audio(), Ct);
        Assert.True((await gastAntwort.LesenAsync<DurchsageDto>()).Extern);
        Assert.Equal(2, (await (await _client.HolenAsync($"{Org}/gast/funk/{link.Token}/durchsagen")).LesenAsync<List<DurchsageDto>>()).Count);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/einsaetze/{id}/funk/gaeste/{link.Link.Id}", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.HolenAsync($"{Org}/gast/funk/{link.Token}")).StatusCode);

        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "durchsage");
        Assert.Contains(log, l => l.Art == "funk_gast");
    }

    [Fact]
    public async Task Funkverwaltung_Kanal_und_Typ()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var uebung = konfiguration.Einsatztypen.Single(t => t.Name == "Übung").Id;
        var v = await (await admin.HolenAsync($"{Org}/verwaltung/funk")).LesenAsync<FunkVerwaltungDto>();
        var leitung = new ZielgruppeDto(false, true, [], []);
        var neu = await (await admin.SendenAsync($"{Org}/verwaltung/funk/kanaele", new KanalAnfrage("Boot 1", true, leitung, leitung))).LesenAsync<KanalDto>();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/verwaltung/funk/kanaele", new KanalAnfrage(string.Empty, true, leitung, leitung))).StatusCode);

        var typ = v.Typen.Single(t => t.EinsatztypId == uebung) with { Kanaele = [neu.Id], Aufbewahrung = "transkript", Externe = false };
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/funk/typen/{typ.EinsatztypId}", typ)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/funk/typen/{typ.EinsatztypId}", typ with { Aufbewahrung = "immer" })).StatusCode);

        v = await (await admin.HolenAsync($"{Org}/verwaltung/funk")).LesenAsync<FunkVerwaltungDto>();
        var gespeichert = v.Typen.Single(t => t.EinsatztypId == typ.EinsatztypId);
        Assert.Equal("transkript", gespeichert.Aufbewahrung);
        Assert.Equal([neu.Id], gespeichert.Kanaele);
        Assert.Contains(v.Kanaele, k => k.Name == "Boot 1");

        var test = await (await admin.SendenAsync($"{Org}/verwaltung/funk/test/medien", new { })).LesenAsync<VerbindungstestDto>();
        Assert.False(test.Ok);
    }

    [Fact]
    public async Task Mailalarm_Regel_Pruefung_und_Webhook()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Übung").Id;
        var regel = new MailregelDto(typ, true, ["Wasserrettung"], false, ["kapo.example"], false, false, true, []);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/mailalarm/regeln/{typ}", regel)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/mailalarm/regeln/{typ}", regel with { Absender = ["kein absender"] })).StatusCode);

        var p = await (await admin.SendenAsync($"{Org}/verwaltung/mailalarm/pruefen", new MailpruefungAnfrage(null, "elz@kapo.example", "Wasserrettung Aare", "2600000 1200000"))).LesenAsync<MailpruefungDto>();
        Assert.Equal("passt", p.Ergebnis);
        Assert.Equal(typ, p.EinsatztypId);
        Assert.Equal(46.951, p.Breite!.Value, 3);

        // Webhook ohne gültigen Schlüssel
        var roh = new ByteArrayContent(Encoding.UTF8.GetBytes("From: spam@andere.example\r\nSubject: Wasserrettung\r\n\r\nText"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync(new Uri($"{Org}/mailalarm/webhook?schluessel=falsch", UriKind.Relative), roh, Ct)).StatusCode);

        var schluessel = await (await admin.SendenAsync($"{Org}/verwaltung/mailalarm/schluessel", new { })).LesenAsync<MailschluesselDto>();
        using var anfrage = new HttpRequestMessage(HttpMethod.Post, new Uri($"{Org}/mailalarm/webhook", UriKind.Relative)) { Content = roh };
        anfrage.Headers.Add("X-Swiftwater-Schluessel", schluessel.Schluessel);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(anfrage, Ct)).StatusCode);

        var m = await (await admin.HolenAsync($"{Org}/verwaltung/mailalarm")).LesenAsync<MailalarmDto>();
        var eingang = Assert.Single(m.Verlauf);
        Assert.Equal("absender", eingang.Ergebnis);
        Assert.Equal("webhook", eingang.Weg);
        Assert.True(m.Postfach.SchluesselGesetzt);
    }

    [Fact]
    public async Task Erreichbarkeit_Geraet_Ampel_und_Probealarm()
    {
        var admin = await AdminAsync();
        Assert.Equal("keine", (await (await admin.HolenAsync($"{Org}/meine/erreichbarkeit")).LesenAsync<MeineErreichbarkeitDto>()).Stufe);

        var zustand = new GeraetezustandAnfrage("installation-1", "Android", "Pixel 8", "1.2.0", true, true, "immer", false, false, true, null);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/geraete/zustand", zustand)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/geraete/zustand", zustand with { Plattform = "Windows" })).StatusCode);

        var meine = await (await admin.HolenAsync($"{Org}/meine/erreichbarkeit")).LesenAsync<MeineErreichbarkeitDto>();
        Assert.Equal("gelb", meine.Stufe);
        Assert.Equal(["kritisch_aus"], Assert.Single(meine.Geraete).Gruende);

        var e = await (await admin.HolenAsync($"{Org}/verwaltung/erreichbarkeit")).LesenAsync<ErreichbarkeitDto>();
        Assert.Contains(e.Personen, x => x.Stufe == "gelb" && x.Geraete.Count == 1);
        var einstellungen = e.Einstellungen with { Mindestversion = "1.3", Probealarm = true };
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/erreichbarkeit/einstellungen", einstellungen)).StatusCode);
        e = await (await admin.HolenAsync($"{Org}/verwaltung/erreichbarkeit")).LesenAsync<ErreichbarkeitDto>();
        Assert.NotNull(e.NaechsterProbealarm);
        Assert.Contains("version", e.Personen.SelectMany(x => x.Geraete).Single().Gruende);

        var test = await (await admin.SendenAsync($"{Org}/verwaltung/erreichbarkeit/test", new { })).LesenAsync<VersandDto>();
        Assert.Equal(1, test.Empfaenger);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/geraete/quittung", new QuittungAnfrage("installation-1"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/faelligkeiten", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync(new Uri($"{Org}/faelligkeiten/cron", UriKind.Relative), null, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/geraete/zustand/installation-1", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal("keine", (await (await admin.HolenAsync($"{Org}/meine/erreichbarkeit")).LesenAsync<MeineErreichbarkeitDto>()).Stufe);
    }
}
