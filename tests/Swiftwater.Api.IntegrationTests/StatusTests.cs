using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Sicherheit.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 11c: Statusmeldungen und Eintreffzeit (ST-01 bis ST-09) über die API mit SQL Server.</summary>
public sealed class StatusTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private static async Task<EinsatzkraftDto> IchAsync(HttpClient admin, Guid id)
    {
        var lage = await (await admin.HolenAsync($"{Org}/einsaetze/{id}")).LesenAsync<EinsatzLageDto>();
        Assert.NotNull(lage.Status);
        return Assert.Single(lage.Einsatzkraefte);
    }

    private static Task<HttpResponseMessage> StandortAsync(HttpClient admin, double breite, double laenge) =>
        admin.SendenAsync($"{Org}/standort", new StandortAnfrage(breite, laenge, 10, false));

    [Fact]
    public async Task Einstellungen_pruefen_und_speichern()
    {
        var admin = await AdminAsync();
        var v = await (await admin.HolenAsync($"{Org}/status-einstellungen")).LesenAsync<StatusvorgabenDto>();
        Assert.Contains(v.Liste, s => s is { Code: "lost", System: true });
        Assert.Equal(1.4, v.Umwegfaktor);

        // Ohne Systemstatus speichern: sie kommen wieder dazu; eigener Status erhält einen Code.
        var neu = v with { Liste = [.. v.Liste.Where(s => !s.System), new StatusartDto(string.Empty, "Material holen", "#aa3300", false, true, false)], Umwegfaktor = 1.6 };
        var gespeichert = await (await admin.ErsetzenAsync($"{Org}/status-einstellungen", neu)).LesenAsync<StatusvorgabenDto>();
        Assert.Contains(gespeichert.Liste, s => s.Code == "travel");
        Assert.StartsWith("c_", gespeichert.Liste.Single(s => s.Name == "Material holen").Code, StringComparison.Ordinal);
        Assert.Equal(1.6, gespeichert.Umwegfaktor);

        var falsch = v with { Liste = [.. v.Liste, new StatusartDto(string.Empty, "Rot", "rot", false, true, false)] };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/status-einstellungen", falsch)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/status-einstellungen", v with { RoutingArt = "osrm", RoutingUrl = "ftp://x" })).StatusCode);
    }

    [Fact]
    public async Task Automatik_Wasserzeit_und_Ziel()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Status", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();
        var id = einsatz.Id;

        // Koordinator: kein Ziel, Anfangsstatus «Im Auftrag»
        var koordinator = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{id}/annehmen", new AnnehmenAnfrage(koordinator, true))).EnsureSuccessStatusCode();
        Assert.Equal("task", (await IchAsync(admin, id)).Status);
        (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/pls", new PlsAnfrage(46.95, 7.44, null))).EnsureSuccessStatusCode();

        // Wechsel auf «Anfahrt direkt»: Ziel PLS, ohne Standort «Kein Standort», dann unterwegs
        var direkt = konfiguration.Einrueckoptionen.Single(o => o.Code == "direct").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{id}/annehmen", new AnnehmenAnfrage(direkt, true))).EnsureSuccessStatusCode();
        var ich = await IchAsync(admin, id);
        Assert.Equal("nopos", ich.Status);
        Assert.Equal("pls", ich.Ziel!.Art);

        (await StandortAsync(admin, 46.90, 7.44)).EnsureSuccessStatusCode();
        ich = await IchAsync(admin, id);
        Assert.Equal("travel", ich.Status);
        Assert.Equal("schaetzung", ich.EtaQuelle);
        Assert.True(ich.Eta > DateTimeOffset.UtcNow.AddMinutes(5));

        // Im Radius (300 m) vor Ort, dann weit weg: Warnung «Ziel unbekannt» (die Leitung sieht sie)
        (await StandortAsync(admin, 46.9505, 7.4405)).EnsureSuccessStatusCode();
        Assert.Equal("site", (await IchAsync(admin, id)).Status);
        (await StandortAsync(admin, 46.96, 7.44)).EnsureSuccessStatusCode();
        Assert.Equal("lost", (await IchAsync(admin, id)).Status);

        // Von Hand gesetzt: die Automatik lässt ihn stehen
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/status", new StatusSetzenAnfrage(null, "pause", null))).StatusCode);
        (await StandortAsync(admin, 46.9501, 7.4401)).EnsureSuccessStatusCode();
        Assert.Equal("pause", (await IchAsync(admin, id)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/status", new StatusSetzenAnfrage(null, "gibtsnicht", null))).StatusCode);

        // Im Wasser startet die Wasserzeit; ihr Ende stellt den Status davor wieder her (ST-07)
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/status", new StatusSetzenAnfrage(null, "water", null))).StatusCode);
        var stand = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/sicherheit")).LesenAsync<SicherheitsstandDto>();
        Assert.Single(stand.Wasserzeiten);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/einsaetze/{id}/wasserzeit/ende", new WasserzeitAnfrage(null, null))).StatusCode);
        Assert.Equal("pause", (await IchAsync(admin, id)).Status);

        // Neues Ziel (Punkt): unterwegs dorthin
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/status", new StatusSetzenAnfrage(null, "site", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/ziel", new ZielSetzenAnfrage(null, "punkt", null, 46.97, 7.46, "Brücke"))).StatusCode);
        ich = await IchAsync(admin, id);
        Assert.Equal("travel", ich.Status);
        Assert.Equal("Brücke", ich.Ziel!.Name);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/ziel", new ZielSetzenAnfrage(null, "markierung", Guid.NewGuid(), null, null, null))).StatusCode);

        // «Eintreffen in X min» von Hand
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/status", new StatusSetzenAnfrage(null, null, 12))).StatusCode);
        Assert.Equal("manuell", (await IchAsync(admin, id)).EtaQuelle);

        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "status");
        Assert.Contains(log, l => l.Art == "ziel");
        Assert.Contains(log, l => l.Art == "eta");
    }
}
