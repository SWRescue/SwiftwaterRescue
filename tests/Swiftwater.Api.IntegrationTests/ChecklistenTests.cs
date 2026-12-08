using System.Net;
using Swiftwater.Checklisten.Contracts;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 8: Checklisten über die API mit SQL Server.</summary>
public sealed class ChecklistenTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    [Fact]
    public async Task Vorlagen_ausfuellen_Mangel_und_Listen_nach_dem_Einsatz()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;

        var annehmen = await (await admin.SendenAsync($"{Org}/verwaltung/checklisten", new ChecklisteAnfrage(
            "Persönliche Ausrüstung", "Vor dem Einsatz", [new ChecklistenpunktDto(null, "Helm", "haken"), new ChecklistenpunktDto(null, "Wurfsäcke", "zahl")], [typ], "alle", null, "annehmen", null)))
            .LesenAsync<ChecklisteDto>();
        var ende = await (await admin.SendenAsync($"{Org}/verwaltung/checklisten", new ChecklisteAnfrage(
            "Nach dem Einsatz", null, [new ChecklistenpunktDto(null, "Material gereinigt", "haken")], null, "alle", null, "ende", null)))
            .LesenAsync<ChecklisteDto>();
        var falsch = await admin.SendenAsync($"{Org}/verwaltung/checklisten", new ChecklisteAnfrage("Leer", null, [], null, "alle", null, "annehmen", null));
        Assert.Equal("checklisten.punkte", await falsch.CodeAsync());

        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Checklisten", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();

        // Ohne Teilnahme keine Listen.
        var ohne = await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/checklisten");
        Assert.Equal(HttpStatusCode.Forbidden, ohne.StatusCode);

        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();

        var listen = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/checklisten")).LesenAsync<EinsatzChecklistenDto>();
        var liste = Assert.Single(listen.Listen, l => l.ChecklisteId == annehmen.Id);
        Assert.DoesNotContain(listen.Listen, l => l.ChecklisteId == ende.Id);
        Assert.False(liste.Begonnen);

        var helm = annehmen.Punkte[0].Id!;
        var r = await (await admin.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/checklisten/{annehmen.Id}/punkte/{helm}", new PunktwertAnfrage("1"))).LesenAsync<ChecklistenlaufDto>();
        Assert.Equal("1", r.Punkte[0].Wert);
        var zahl = await admin.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/checklisten/{annehmen.Id}/punkte/{annehmen.Punkte[1].Id}", new PunktwertAnfrage("viele"));
        Assert.Equal("checklisten.zahl", await zahl.CodeAsync());

        r = await (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/checklisten/{annehmen.Id}/maengel", new MangelAnfrage(helm, "Riemen gerissen", true))).LesenAsync<ChecklistenlaufDto>();
        Assert.Equal("Riemen gerissen", Assert.Single(r.Punkte[0].Maengel).Bemerkung);
        r = await (await admin.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/checklisten/{annehmen.Id}/erledigt", new ChecklisteErledigtAnfrage(true))).LesenAsync<ChecklistenlaufDto>();
        Assert.NotNull(r.Erledigt);

        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "checkliste_erledigt");

        // Benutzte Vorlagen werden beim Löschen nur deaktiviert.
        (await admin.DeleteAsync(new Uri($"{Org}/verwaltung/checklisten/{annehmen.Id}", UriKind.Relative), TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        var vorlagen = await (await admin.HolenAsync($"{Org}/verwaltung/checklisten")).LesenAsync<List<ChecklisteDto>>();
        Assert.False(vorlagen.Single(v => v.Id == annehmen.Id).Aktiv);

        // CL-06: nach dem Ende erscheint die Liste «nach Einsatzende» unter «Meine».
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).EnsureSuccessStatusCode();
        var meine = await (await admin.HolenAsync($"{Org}/meine/checklisten")).LesenAsync<MeineChecklistenDto>();
        Assert.Contains(meine.Listen, l => l.EinsatzId == einsatz.Id && l.Liste.ChecklisteId == ende.Id);
        (await admin.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/checklisten/{ende.Id}/erledigt", new ChecklisteErledigtAnfrage(true))).EnsureSuccessStatusCode();
        meine = await (await admin.HolenAsync($"{Org}/meine/checklisten")).LesenAsync<MeineChecklistenDto>();
        Assert.DoesNotContain(meine.Listen, l => l.EinsatzId == einsatz.Id);
    }
}
