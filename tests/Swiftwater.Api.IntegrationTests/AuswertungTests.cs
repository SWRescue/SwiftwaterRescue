using System.Net;
using System.Net.Http.Json;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 9d: Statistik und «Meine Einsätze» (LO-02, LO-04 bis LO-06, LO-12) über die API mit SQL Server.</summary>
public sealed class AuswertungTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Statistik_und_meine_Einsaetze_mit_Einsicht()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator");

        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ.Id, "Statistik", null, null, null, true, null, true))).LesenAsync<EinsatzKurzDto>();
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option.Id, true))).EnsureSuccessStatusCode();
        (await admin.SendenAsync($"{Org}/standort", new StandortAnfrage(46.95, 7.44, 10, true))).EnsureSuccessStatusCode();
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).EnsureSuccessStatusCode();

        // LO-02: Einsatzstatistik mit Kennzahlen je Typ
        var statistik = await (await admin.HolenAsync($"{Org}/verwaltung/statistik/einsaetze?typ={typ.Id}&art=einsatz")).LesenAsync<EinsatzstatistikDto>();
        var eintrag = Assert.Single(statistik.Einsaetze, e => e.Id == einsatz.Id);
        Assert.Equal(1, eintrag.Teilnehmende);
        Assert.True(eintrag.Aufgezeichnet);
        Assert.Equal(typ.Id, Assert.Single(statistik.Typen).EinsatztypId);
        Assert.DoesNotContain((await (await admin.HolenAsync($"{Org}/verwaltung/statistik/einsaetze?art=uebung&typ={typ.Id}")).LesenAsync<EinsatzstatistikDto>()).Einsaetze, e => e.Id == einsatz.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.HolenAsync($"{Org}/verwaltung/statistik/einsaetze?art=x")).StatusCode);

        // LO-05: pro Person, auf einen Einsatz eingeschränkt
        var personen = await (await admin.HolenAsync($"{Org}/verwaltung/statistik/personen?einsatz={einsatz.Id}")).LesenAsync<PersonenstatistikDto>();
        var person = Assert.Single(personen.Personen);
        Assert.Equal(1, person.Einsaetze);
        Assert.Equal(option.Name, Assert.Single(person.Einrueckoptionen).Name);
        Assert.Single(personen.Monate);

        // LO-06: eigene Statistik
        var meine = await (await admin.HolenAsync($"{Org}/meine/einsaetze/statistik")).LesenAsync<PersonenstatistikDto>();
        Assert.True(Assert.Single(meine.Personen).Einsaetze >= 1);

        // LO-04: Standard anonym, die eigene Person bleibt erkennbar
        var liste = await (await admin.HolenAsync($"{Org}/meine/einsaetze")).LesenAsync<MeineEinsaetzeDto>();
        Assert.Equal("anonym", liste.Einsicht.Art);
        Assert.Contains(liste.Einsaetze, e => e.Id == einsatz.Id && e.Replay && e.Einrueckoption == option.Name);
        var log = await (await admin.HolenAsync($"{Org}/meine/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "annahme" && l.KontoId != Guid.Empty);
        var replay = await (await admin.HolenAsync($"{Org}/meine/einsaetze/{einsatz.Id}/replay")).LesenAsync<ReplayDto>();
        Assert.Empty(replay.Einsatz.Personen);

        // LO-12: Knöpfe und Art einstellen
        var gespeichert = await (await admin.PutAsJsonAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("vollstaendig", ["log"]), Ct)).LesenAsync<EinsichtDto>();
        Assert.Equal(["log"], gespeichert.Knoepfe);
        Assert.Equal(HttpStatusCode.OK, (await admin.HolenAsync($"{Org}/meine/einsaetze/{einsatz.Id}/log")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.HolenAsync($"{Org}/meine/einsaetze/{einsatz.Id}/replay")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("x", []), Ct)).StatusCode);

        (await admin.PutAsJsonAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("aus", ["log", "replay"]), Ct)).EnsureSuccessStatusCode();
        Assert.Empty((await (await admin.HolenAsync($"{Org}/meine/einsaetze")).LesenAsync<MeineEinsaetzeDto>()).Einsaetze);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.HolenAsync($"{Org}/meine/einsaetze/{einsatz.Id}/log")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.HolenAsync($"{Org}/meine/einsaetze/statistik")).StatusCode);

        (await admin.PutAsJsonAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("anonym", ["log", "replay", "aar", "aar_word", "aar_pdf"]), Ct)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.HolenAsync($"{Org}/meine/einsaetze/{Guid.NewGuid()}/log")).StatusCode);
    }

    [Fact]
    public async Task Ohne_Anmeldung_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(new Uri($"{Org}/verwaltung/statistik/einsaetze", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(new Uri($"{Org}/meine/einsaetze", UriKind.Relative), Ct)).StatusCode);
    }
}
