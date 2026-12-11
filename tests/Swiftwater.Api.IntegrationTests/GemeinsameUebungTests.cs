using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Planungen.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 10d-4: gemeinsame Übung zweier Partnerorganisationen (PO-10).</summary>
public sealed class GemeinsameUebungTests(FoederationApi api) : IClassFixture<FoederationApi>
{
    private const string A = "/api/t/" + SwiftwaterApi.TestMandant;
    private const string B = "/api/t/" + FoederationApi.Zweiter;
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task Uebung_bietet_Partner_auf_und_setzt_dessen_Uebungsleitung()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var ich = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;
        var typA = (await (await admin.HolenAsync($"{A}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>()).Einsatztypen.Single(t => t.Name == "Übung").Id;
        var typB = (await (await admin.HolenAsync($"{B}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>()).Einsatztypen.Single(t => t.Name == "Übung").Id;
        var gruppeB = await (await admin.SendenAsync($"{B}/gruppen", new GruppeSpeichernAnfrage("Partnergruppe", null, false, true, [ich]))).LesenAsync<GruppeDto>();
        var partnerB = await (await admin.SendenAsync($"{A}/verwaltung/partner", new PartnerSpeichernDto(
            "Partner Zwei", PartnerartDto.Intern, null, FoederationApi.Zweiter, true, null, true, null, [new TypzuordnungDto(typB.ToString(), typA)]))).LesenAsync<PartnerGespeichertDto>();
        Assert.Equal(HttpStatusCode.OK, (await admin.SendenAsync($"{B}/verwaltung/partner", new PartnerSpeichernDto(
            "Partner Eins", PartnerartDto.Intern, null, SwiftwaterApi.TestMandant, true, null, false, [gruppeB.Id], [new TypzuordnungDto(typA.ToString(), typB)]))).StatusCode);

        // Auswahl im Formular: freigegebene Gruppen und Personen des Partners
        var optionen = await (await admin.HolenAsync($"{A}/verwaltung/planungen/partner?typ={typA}")).LesenAsync<IReadOnlyList<PartnerAufgebotDto>>();
        var b = Assert.Single(optionen);
        Assert.Equal([gruppeB.Id], b.Gruppen.Select(g => g.Id));
        Assert.Contains(b.Personen!, p => p.Id == ich);

        // Nur Gruppen des Partners aufgeboten: gilt als Aufgebot
        var planung = await (await admin.SendenAsync($"{A}/verwaltung/planungen", new PlanungAnfrage(
            "Gemeinsame Übung", "Übung: Besammlung an der Aare", typA, [ich], null, null, false, false, null, null, null, null, false, true, null, null, false,
            [new PlanungPartnerDto(partnerB.Id, [gruppeB.Id], [ich])]))).LesenAsync<PlanungDto>();
        Assert.Equal([ich], Assert.Single(planung.Daten.Partner!).Leitung);

        // Die Übungsleitung des Partners sieht die Übung bei sich (nur lesend)
        var beiB = await (await admin.HolenAsync($"{B}/planungen/partner")).LesenAsync<IReadOnlyList<PartnerplanungDto>>();
        var eintrag = Assert.Single(beiB);
        Assert.Equal("Partner Eins", eintrag.Organisation);
        Assert.Equal("Gemeinsame Übung", eintrag.Titel);
        Assert.Null(eintrag.Gestartet);

        // Start: verknüpfter Einsatz bei B mit der Übungsleitung des Partners (Rechte ohne Teilnahme)
        var gestartet = await (await admin.SendenAsync($"{A}/planungen/{planung.Id}/start", new { })).LesenAsync<PlanungGestartetDto>();
        var lageA = await (await admin.HolenAsync($"{A}/einsaetze/{gestartet.EinsatzId}")).LesenAsync<EinsatzLageDto>();
        Assert.Null(Assert.Single(lageA.Gemeinsam!.Organisationen).Fehler);
        var einsatzB = Assert.Single(await (await admin.HolenAsync($"{B}/einsaetze")).LesenAsync<IReadOnlyList<EinsatzKurzDto>>(), e => e.Beendet is null);
        var lageB = await (await admin.HolenAsync($"{B}/einsaetze/{einsatzB.Id}")).LesenAsync<EinsatzLageDto>();
        Assert.False(lageB.Ich.Teilnehmend);
        Assert.True(lageB.Ich.Leitung);
        Assert.NotNull(Assert.Single(await (await admin.HolenAsync($"{B}/planungen/partner")).LesenAsync<IReadOnlyList<PartnerplanungDto>>()).Gestartet);

        // Nach dem Ende verschwindet die Übung beim Partner
        var optionA = (await (await admin.HolenAsync($"{A}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>()).Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{A}/einsaetze/{gestartet.EinsatzId}/annehmen", new AnnehmenAnfrage(optionA, true))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{A}/einsaetze/{gestartet.EinsatzId}/beenden", new { })).StatusCode);
        Assert.Empty(await (await admin.HolenAsync($"{B}/planungen/partner")).LesenAsync<IReadOnlyList<PartnerplanungDto>>());
    }
}
