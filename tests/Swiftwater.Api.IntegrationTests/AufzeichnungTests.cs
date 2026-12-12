using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Lage.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 9a: Aufzeichnung und Replay (AR-01 bis AR-05) über die API mit SQL Server.</summary>
public sealed class AufzeichnungTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Aufzeichnen_steuern_Replay_und_Loeschen()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        Assert.False(typ.Aufzeichnung);

        // AR-01: beim Start wählbar, übersteuert die Vorauswahl des Typs
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ.Id, "Aufzeichnung", null, null, null, true, null, true))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "direct").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();
        var lage = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}")).LesenAsync<EinsatzLageDto>();
        Assert.Equal("Laeuft", lage.Einsatz.Aufzeichnung);

        // AR-03: Standortmeldungen werden aufgezeichnet, in der Pause nicht
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/standort", new StandortAnfrage(46.95, 7.44, 10, true))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/aufzeichnung", new AufzeichnungAnfrage("pause"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/standort", new StandortAnfrage(46.96, 7.45, 10, false))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/aufzeichnung", new AufzeichnungAnfrage("pause"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/aufzeichnung", new AufzeichnungAnfrage("fortsetzen"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/standort", new StandortAnfrage(46.97, 7.46, 10, true))).StatusCode);
        await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/markierungen", new MarkierungAnfrage(Lageform.Punkt, "Boot", "#3366ff", null, [[46.95, 7.44]]));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).StatusCode);

        // AR-04: Replay in der Verwaltung
        var liste = await (await admin.HolenAsync($"{Org}/verwaltung/aufzeichnungen")).LesenAsync<List<AufgezeichneterEinsatzDto>>();
        Assert.Contains(liste, e => e.Id == einsatz.Id);
        var replay = await (await admin.HolenAsync($"{Org}/verwaltung/aufzeichnungen/{einsatz.Id}")).LesenAsync<ReplayDto>();
        Assert.Equal(2, replay.Abschnitte.Count);
        Assert.All(replay.Abschnitte, a => Assert.NotNull(a.Bis));
        var spur = Assert.Single(replay.Spuren);
        Assert.Equal("Person", spur.Art);
        Assert.Equal(2, spur.Punkte.Count);
        Assert.Single(replay.Markierungen);
        Assert.Contains(replay.Log, l => l.Art == "aufzeichnung" && l.Daten["aktion"] == "pause");

        var raster = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/absuche")).LesenAsync<AbsucheDto>();
        Assert.NotEmpty(raster.Punkte);

        // AR-05: löschen; Log bleibt, das Standortraster entfällt (SG-25)
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/verwaltung/aufzeichnungen/{einsatz.Id}", UriKind.Relative), Ct)).StatusCode);
        raster = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/absuche")).LesenAsync<AbsucheDto>();
        Assert.Empty(raster.Punkte);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.HolenAsync($"{Org}/verwaltung/aufzeichnungen/{einsatz.Id}")).StatusCode);
        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "aufzeichnung" && l.Daten["aktion"] == "geloescht");
    }

    [Fact]
    public async Task Replay_braucht_das_Recht_Auswerten() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(new Uri($"{Org}/verwaltung/aufzeichnungen", UriKind.Relative), Ct)).StatusCode);
}
