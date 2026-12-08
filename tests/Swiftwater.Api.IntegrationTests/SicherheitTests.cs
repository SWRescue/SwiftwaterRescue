using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Sicherheit.Contracts;
using Swiftwater.Umwelt.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 6: Notruf, Wasserzeit und Einstellungen von Sicherheit, Umwelt und Helikoptern über die API mit SQL Server.</summary>
public sealed class SicherheitTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private static async Task<Guid> EinsatzMitLeitungAsync(HttpClient admin)
    {
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Sicherheit", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();
        return einsatz.Id;
    }

    [Fact]
    public async Task Notruf_und_Wasserzeit_im_Einsatz()
    {
        var admin = await AdminAsync();
        var id = await EinsatzMitLeitungAsync(admin);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/wassertemperatur", new WassertemperaturAnfrage(8))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{id}/wasserzeit/start", new WasserzeitAnfrage(null, "dry"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{id}/notrufe", new NotrufAnfrage(46.95, 7.44))).StatusCode);

        var stand = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/sicherheit")).LesenAsync<SicherheitsstandDto>();
        Assert.Equal(8, stand.Temperatur!.Grad);
        var w = Assert.Single(stand.Wasserzeiten);
        Assert.Equal("dry", w.Kaelteschutz);
        Assert.Equal(45 * 60, w.RichtwertS);
        var n = Assert.Single(stand.Notrufe);
        Assert.True(n.Eigener);

        // Den eigenen Notruf quittiert man nicht, man beendet ihn.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/einsaetze/{id}/notrufe/{n.Id}/quittieren", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{id}/notrufe/{n.Id}/beenden", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{id}/wasserzeit/ende", new WasserzeitAnfrage(null, null))).StatusCode);

        stand = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/sicherheit")).LesenAsync<SicherheitsstandDto>();
        Assert.Empty(stand.Notrufe);
        Assert.Empty(stand.Wasserzeiten);

        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/log")).LesenAsync<List<EinsatzlogDto>>();
        foreach (var art in new[] { "wz_temperatur", "wz_start", "sos", "sos_ende", "wz_ende" })
        {
            Assert.Contains(log, l => l.Art == art);
        }
    }

    [Fact]
    public async Task Einstellungen_speichern_und_pruefen()
    {
        var admin = await AdminAsync();
        var s = await (await admin.HolenAsync($"{Org}/verwaltung/sicherheit")).LesenAsync<SicherheitseinstellungenDto>();
        var neu = s with { Notruf = s.Notruf with { Empfaenger = "leitung", CountdownS = 3 } };
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/sicherheit", neu)).StatusCode);
        var falsch = s with { Wasserzeit = s.Wasserzeit with { Baender = [20, 10] } };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/sicherheit", falsch)).StatusCode);
        s = await (await admin.HolenAsync($"{Org}/verwaltung/sicherheit")).LesenAsync<SicherheitseinstellungenDto>();
        Assert.Equal("leitung", s.Notruf.Empfaenger);
        Assert.Equal(3, s.Notruf.CountdownS);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/umwelt", new UmwelteinstellungenDto(30, 4, true))).StatusCode);
        Assert.Equal(new UmwelteinstellungenDto(30, 4, true), await (await admin.HolenAsync($"{Org}/verwaltung/umwelt")).LesenAsync<UmwelteinstellungenDto>());

        var h = await (await admin.HolenAsync($"{Org}/verwaltung/helikopter")).LesenAsync<HelikoptereinstellungenDto>();
        var hNeu = h with { Filter = "rettung", Rettungsliste = [new RettungskennungDto("RGA", "Rega"), new RettungskennungDto("TGA", "TCS")] };
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/helikopter", hNeu)).StatusCode);
        h = await (await admin.HolenAsync($"{Org}/verwaltung/helikopter")).LesenAsync<HelikoptereinstellungenDto>();
        Assert.Equal("rettung", h.Filter);
        Assert.Equal(["RGA", "TGA"], h.Rettungsliste.Select(r => r.Kennung));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/helikopter", h with { Quellen = ["opensky"] })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/ich/kaelteschutz", new MeinKaelteschutzAnfrage("wet"))).StatusCode);
        Assert.Equal("wet", (await (await admin.HolenAsync($"{Org}/ich/kaelteschutz")).LesenAsync<PersoenlicherKaelteschutzDto>()).Kaelteschutz);
    }

    [Fact]
    public async Task Ohne_Anmeldung_verboten()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(new Uri($"{Org}/verwaltung/sicherheit", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
    }
}
