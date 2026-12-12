using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 4: Einsatz starten, Sichtbarkeit, Teilnahme, Leitung, Nachrichten, Rettlinge, Externe, Log, Push.</summary>
public sealed class EinsatzTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private static readonly string[] OhneRettlinge = ["res"];
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private async Task<(HttpClient Client, Guid KontoId)> MitgliedAsync(string name)
    {
        var admin = await AdminAsync();
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage(name, name, null, "Vorlaeufig-2026!", null))).LesenAsync<MitgliedDto>();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(name, "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-" + name + "-2026!"))).EnsureSuccessStatusCode();
        return (api.Mit(await _client.AnmeldenAsync(name, "Eigenes-" + name + "-2026!")), mitglied.KontoId);
    }

    private static async Task<Guid> IchAsync(HttpClient client) => (await (await client.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;

    private static async Task<GruppeDto> GruppeAsync(HttpClient admin, string name, params Guid[] mitglieder) =>
        await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage(name, null, false, true, [await IchAsync(admin), .. mitglieder]))).LesenAsync<GruppeDto>();

    private static async Task<EinsatzkonfigurationDto> KonfigurationAsync(HttpClient admin) =>
        await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();

    private static async Task<Guid> OptionAsync(HttpClient admin, string code) =>
        (await KonfigurationAsync(admin)).Einrueckoptionen.Single(o => o.Code == code).Id;

    private static async Task<EinsatzKurzDto> StartenAsync(HttpClient client, Guid typ, params Guid[] gruppen)
    {
        var antwort = await client.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Person in der Aare", null, gruppen, null, false, null));
        return await antwort.LesenAsync<EinsatzKurzDto>();
    }

    private static async Task<EinsatzLageDto> LageAsync(HttpClient client, Guid id) =>
        await (await client.HolenAsync($"{Org}/einsaetze/{id}")).LesenAsync<EinsatzLageDto>();

    private static Task<HttpResponseMessage> AnnehmenAsync(HttpClient client, Guid einsatz, Guid option, bool wechseln = true) =>
        client.SendenAsync($"{Org}/einsaetze/{einsatz}/annehmen", new AnnehmenAnfrage(option, wechseln));

    private static async Task<Guid> TypAsync(HttpClient admin, string name) =>
        (await KonfigurationAsync(admin)).Einsatztypen.Single(t => t.Name == name).Id;

    [Fact]
    public async Task Start_Sichtbarkeit_Annahme_Leitung_und_Ende()
    {
        var admin = await AdminAsync();
        var (boot, bootId) = await MitgliedAsync("boot1");
        var (fremd, _) = await MitgliedAsync("fremd1");
        var gruppe = await GruppeAsync(admin, "Boot 1", bootId);
        var einsatz = await StartenAsync(admin, await TypAsync(admin, "Einsatz"), gruppe.Id);

        // EI-17: Aufgebotene sehen den Einsatz, andere nicht.
        var sicht = await (await boot.HolenAsync($"{Org}/einsaetze")).LesenAsync<List<EinsatzKurzDto>>();
        Assert.Contains(sicht, e => e.Id == einsatz.Id && e.Aufgeboten && !e.Teilnehmend);
        Assert.DoesNotContain(await (await fremd.HolenAsync($"{Org}/einsaetze")).LesenAsync<List<EinsatzKurzDto>>(), e => e.Id == einsatz.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await fremd.HolenAsync($"{Org}/einsaetze/{einsatz.Id}")).StatusCode);

        // EI-04: Annehmen mit Einrückoption; ohne Leitung kein Beenden.
        Assert.Equal(HttpStatusCode.NoContent, (await AnnehmenAsync(boot, einsatz.Id, await OptionAsync(admin, "direct"))).StatusCode);
        var lage = await LageAsync(boot, einsatz.Id);
        Assert.True(lage.Ich.Teilnehmend);
        Assert.False(lage.Ich.Leitung);
        Assert.Contains(lage.Einsatzkraefte, k => k.KontoId == bootId);
        var verboten = await boot.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { });
        Assert.Equal("einsatz.keine_leitung", await verboten.CodeAsync());

        // EI-10: Leitung nur mit Teilnahme; die startende Person nimmt mit «Koordinator» teil.
        Assert.False((await LageAsync(admin, einsatz.Id)).Ich.Leitung);
        Assert.Equal(HttpStatusCode.NoContent, (await AnnehmenAsync(admin, einsatz.Id, await OptionAsync(admin, "coordinator"))).StatusCode);
        var lageLeitung = await LageAsync(admin, einsatz.Id);
        Assert.True(lageLeitung.Ich.Leitung);

        // EI-09: Spezialrolle setzen.
        var rolle = lageLeitung.Spezialrollen.First(r => !r.Leitung);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/einsatzkraefte/{bootId}/rolle", new SpezialrolleAnfrage(rolle.Id))).StatusCode);
        Assert.Contains((await LageAsync(admin, einsatz.Id)).Einsatzkraefte, k => k.KontoId == bootId && k.SpezialrolleId == rolle.Id);

        // EI-28: Beitritt für alle macht den Einsatz für alle sichtbar.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beitritt", new BeitrittAnfrage(true))).StatusCode);
        Assert.Contains(await (await fremd.HolenAsync($"{Org}/einsaetze")).LesenAsync<List<EinsatzKurzDto>>(), e => e.Id == einsatz.Id);

        // EI-12: Beenden; alle treten aus, der Einsatz bleibt 24 Stunden sichtbar.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).StatusCode);
        var nachher = await LageAsync(boot, einsatz.Id);
        Assert.NotNull(nachher.Einsatz.Beendet);
        Assert.False(nachher.Ich.Teilnehmend);
        Assert.Equal("einsatz.beendet", await (await AnnehmenAsync(boot, einsatz.Id, await OptionAsync(admin, "direct"))).CodeAsync());

        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "start");
        Assert.Contains(log, l => l.Art == "rolle");
        Assert.Contains(log, l => l.Art == "ende");
    }

    [Fact]
    public async Task Nur_eine_Teilnahme_gleichzeitig()
    {
        var admin = await AdminAsync();
        var (person, personId) = await MitgliedAsync("wechsel1");
        var gruppe = await GruppeAsync(admin, "Wechsel", personId);
        var typ = await TypAsync(admin, "Einsatz");
        var erster = await StartenAsync(admin, typ, gruppe.Id);
        var zweiter = await StartenAsync(admin, typ, gruppe.Id);
        var option = await OptionAsync(admin, "base");

        Assert.Equal(HttpStatusCode.NoContent, (await AnnehmenAsync(person, erster.Id, option, wechseln: false)).StatusCode);
        Assert.Equal("einsatz.andere_teilnahme", await (await AnnehmenAsync(person, zweiter.Id, option, wechseln: false)).CodeAsync());
        Assert.Equal(erster.Id, (await LageAsync(person, zweiter.Id)).Ich.AndererEinsatzId);

        Assert.Equal(HttpStatusCode.NoContent, (await AnnehmenAsync(person, zweiter.Id, option)).StatusCode);
        Assert.False((await LageAsync(person, erster.Id)).Ich.Teilnehmend);
        Assert.True((await LageAsync(person, zweiter.Id)).Ich.Teilnehmend);

        // Option einer anderen Kategorie passt nicht.
        Assert.Equal("einsatz.option_ungueltig", await (await AnnehmenAsync(person, zweiter.Id, await OptionAsync(admin, "s_site"))).CodeAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await person.SendenAsync($"{Org}/einsaetze/{zweiter.Id}/austreten", new { })).StatusCode);
        Assert.False((await LageAsync(person, zweiter.Id)).Ich.Teilnehmend);
    }

    [Fact]
    public async Task Nachrichten_Rettlinge_Externe_und_Standort()
    {
        var admin = await AdminAsync();
        var adminId = await IchAsync(admin);
        var (person, personId) = await MitgliedAsync("inhalt1");
        var gruppe = await GruppeAsync(admin, "Inhalt", personId);
        var einsatz = await StartenAsync(admin, await TypAsync(admin, "Einsatz"), gruppe.Id);

        // Nachrichten nur mit Teilnahme.
        Assert.Equal("nachricht.senden_verboten", await (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/nachrichten", new NachrichtAnfrage("Hallo", null, null, null))).CodeAsync());
        (await AnnehmenAsync(admin, einsatz.Id, await OptionAsync(admin, "coordinator"))).EnsureSuccessStatusCode();
        (await AnnehmenAsync(person, einsatz.Id, await OptionAsync(admin, "direct"))).EnsureSuccessStatusCode();

        var nachricht = await (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/nachrichten", new NachrichtAnfrage("Bin unterwegs", [adminId], null, null))).LesenAsync<NachrichtDto>();
        Assert.Equal([adminId], nachricht.Empfaenger);
        Assert.Contains((await LageAsync(admin, einsatz.Id)).Nachrichten, n => n.Id == nachricht.Id && n.AnMich);
        Assert.Contains((await LageAsync(person, einsatz.Id)).Nachrichten, n => n.Id == nachricht.Id && !n.AnMich);
        var fremd = Guid.NewGuid();
        Assert.Equal("nachricht.empfaenger_ungueltig", await (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/nachrichten", new NachrichtAnfrage("x", [fremd], null, null))).CodeAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/gelesen", new GelesenAnfrage(nachricht.Zeit))).StatusCode);
        Assert.Equal(nachricht.Zeit, (await LageAsync(admin, einsatz.Id)).Ich.GelesenBis);

        // LO-01: Nachrichten im Volltext im Einsatzlog
        var logMitNachricht = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        var imLog = Assert.Single(logMitNachricht, l => l.Art == "nachricht");
        Assert.Equal("Bin unterwegs", imLog.Daten["text"]);
        Assert.True(imLog.Id < 0);

        // Rettlinge: erfassen und markieren dürfen Teilnehmende, entfernen nur die Leitung.
        var rettling = await (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/rettlinge", new RettlingAnfrage("Person 1", "rote Jacke"))).LesenAsync<RettlingDto>();
        Assert.Equal(1, rettling.Nummer);
        Assert.Equal("Vermisst", rettling.Stand);
        var fund = await (await person.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/rettlinge/{rettling.Id}/fundort", new OrtAnfrage(46.95, 7.45))).LesenAsync<RettlingDto>();
        Assert.Equal("StandortBekannt", fund.Stand);
        var gerettet = await (await person.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/rettlinge/{rettling.Id}/gerettet", new GerettetAnfrage(true))).LesenAsync<RettlingDto>();
        Assert.Equal("Gerettet", gerettet.Stand);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.DeleteAsync(Konten.U($"{Org}/einsaetze/{einsatz.Id}/rettlinge/{rettling.Id}"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Konten.U($"{Org}/einsaetze/{einsatz.Id}/rettlinge/{rettling.Id}"), Ct)).StatusCode);
        Assert.Empty((await LageAsync(person, einsatz.Id)).Rettlinge);

        // Externe nur durch die Leitung (EX-01).
        var externe = new ExterneAnfrage("Seepolizei", null, null, "SP", "#123ABC", 46.9, 7.4, null);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/externe", externe)).StatusCode);
        var erfasst = await (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/externe", externe)).LesenAsync<ExterneDto>();
        Assert.Equal("#123abc", erfasst.Farbe);
        Assert.Contains((await LageAsync(person, einsatz.Id)).Externe, x => x.Id == erfasst.Id);

        // EI-05: Standort nur mit Option, die ihn teilt; «Koordinator» teilt keinen, ausser manuell gesetzt.
        Assert.Equal(HttpStatusCode.NoContent, (await person.SendenAsync($"{Org}/standort", new StandortAnfrage(46.95, 7.44, 12, false))).StatusCode);
        Assert.Contains((await LageAsync(admin, einsatz.Id)).Einsatzkraefte, k => k.KontoId == personId && k.Breite == 46.95);
        Assert.Equal("einsatz.standort_nicht_geteilt", await (await admin.SendenAsync($"{Org}/standort", new StandortAnfrage(46.95, 7.44, 12, false))).CodeAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/standort", new StandortAnfrage(46.95, 7.44, null, true))).StatusCode);

        var log = await (await person.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "rettling_neu" && l.Person == "inhalt1");
        Assert.Contains(log, l => l.Art == "extern_neu");
    }

    [Fact]
    public async Task Deaktivieren_traegt_aus_laufenden_Einsaetzen_aus()
    {
        var admin = await AdminAsync();
        var (person, personId) = await MitgliedAsync("deaktiv1");
        var gruppe = await GruppeAsync(admin, "Deaktiv", personId);
        var einsatz = await StartenAsync(admin, await TypAsync(admin, "Einsatz"), gruppe.Id);
        (await AnnehmenAsync(person, einsatz.Id, await OptionAsync(admin, "direct"))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/mitglieder/{personId}/deaktivieren", new { })).StatusCode);

        Assert.DoesNotContain((await LageAsync(admin, einsatz.Id)).Einsatzkraefte, k => k.KontoId == personId);
        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "deaktiviert" && l.KontoId == personId);
    }

    [Fact]
    public async Task Ausgeschaltete_Funktion_wird_im_Server_abgelehnt()
    {
        var admin = await AdminAsync();
        var gruppe = await GruppeAsync(admin, "Funktion");
        var typ = await (await admin.SendenAsync($"{Org}/einsatztypen", new EinsatztypSpeichernAnfrage(
            "Ohne Rettlinge", "#336699", "Primaer", "Hoch", null, null, false, true, false, false, false, false, "Optional", null, null, null, null, null, true, null))).LesenAsync<EinsatztypDto>();
        (await admin.ErsetzenAsync($"{Org}/einsatztypen/{typ.Id}/funktionen", OhneRettlinge)).EnsureSuccessStatusCode();
        var einsatz = await StartenAsync(admin, typ.Id, gruppe.Id);
        (await AnnehmenAsync(admin, einsatz.Id, await OptionAsync(admin, "coordinator"))).EnsureSuccessStatusCode();

        var lage = await LageAsync(admin, einsatz.Id);
        Assert.DoesNotContain("res", lage.Funktionen);
        Assert.Equal("funktion.aus", await (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/rettlinge", new RettlingAnfrage("X", null))).CodeAsync());
    }

    [Fact]
    public async Task Testalarm_und_Push_ohne_Firebase()
    {
        var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/testalarm", new TestalarmAnfrage("Kritisch"))).StatusCode);
        Assert.Equal("testalarm.stufe_ungueltig", await (await admin.SendenAsync($"{Org}/testalarm", new TestalarmAnfrage("Laut"))).CodeAsync());
        // EI-42: nach einer Wartezeit, vorher abbrechbar
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/testalarm", new TestalarmAnfrage("Hoch", 30))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/testalarm", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal("testalarm.verzoegerung_ungueltig", await (await admin.SendenAsync($"{Org}/testalarm", new TestalarmAnfrage("Hoch", 61))).CodeAsync());

        var konfiguration = await (await _client.HolenAsync("/api/push/konfiguration")).LesenAsync<PushKonfigurationDto>();
        Assert.False(konfiguration.Aktiv);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendenAsync("/api/push/geraete", new PushGeraetAnfrage("token-1", "Web"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync("/api/push/geraete", new PushGeraetAnfrage("token-1", "Web"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync("/api/push/geraete", new PushGeraetAnfrage("token-1", "Web"))).StatusCode);
        Assert.Equal("push.plattform_ungueltig", await (await admin.SendenAsync("/api/push/geraete", new PushGeraetAnfrage("token-2", "Fax"))).CodeAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync("/api/push/geraete/abmelden", new PushGeraetAnfrage("token-1", "Web"))).StatusCode);
    }
}
