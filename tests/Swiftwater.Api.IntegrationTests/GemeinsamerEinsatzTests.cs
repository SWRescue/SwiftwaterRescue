using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 10d-2: gemeinsamer Einsatz zweier Partnerorganisationen (PO-03, PO-04, PO-05, PO-09).</summary>
public sealed class GemeinsamerEinsatzTests(FoederationApi api) : IClassFixture<FoederationApi>
{
    private const string A = "/api/t/" + SwiftwaterApi.TestMandant;
    private const string B = "/api/t/" + FoederationApi.Zweiter;
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task Start_Kanal_und_Ende_gelten_bei_beiden_Organisationen()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var ich = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;

        var konfigA = await (await admin.HolenAsync($"{A}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var konfigB = await (await admin.HolenAsync($"{B}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typA = konfigA.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        var typB = konfigB.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        await (await admin.SendenAsync($"{A}/gruppen", new GruppeSpeichernAnfrage("Eigene", null, false, true, [ich]))).LesenAsync<GruppeDto>();
        var frei = await (await admin.SendenAsync($"{B}/gruppen", new GruppeSpeichernAnfrage("Freigegeben", null, false, true, [ich]))).LesenAsync<GruppeDto>();
        var gesperrt = await (await admin.SendenAsync($"{B}/gruppen", new GruppeSpeichernAnfrage("Gesperrt", null, false, true, [ich]))).LesenAsync<GruppeDto>();

        // PO-03: B gibt A nur eine Gruppe frei und lässt den Typ von A einen eigenen Typ auslösen.
        var partnerB = await (await admin.SendenAsync($"{A}/verwaltung/partner", new PartnerSpeichernDto(
            "Partner Zwei", PartnerartDto.Intern, null, FoederationApi.Zweiter, true, null, true, null, [new TypzuordnungDto(typB.ToString(), typA)]))).LesenAsync<PartnerGespeichertDto>();
        Assert.Equal(HttpStatusCode.OK, (await admin.SendenAsync($"{B}/verwaltung/partner", new PartnerSpeichernDto(
            "Partner Eins", PartnerartDto.Intern, null, SwiftwaterApi.TestMandant, true, null, false, [frei.Id], [new TypzuordnungDto(typA.ToString(), typB)]))).StatusCode);

        var optionen = await (await admin.HolenAsync($"{A}/einsatztypen/{typA}/aufgebot/partner")).LesenAsync<IReadOnlyList<PartnerAufgebotDto>>();
        var b = Assert.Single(optionen);
        Assert.Null(b.Fehler);
        Assert.Equal([frei.Id], b.Gruppen.Select(g => g.Id));

        // Nicht freigegebene Gruppe: B lehnt ab, A hält den Fehler beim Partner fest.
        var start = new EinsatzStartenAnfrage(typA, "Gemeinsam an der Aare", null, [], null, false, null, null, [new PartnerAuswahl(partnerB.Id, [gesperrt.Id])]);
        var abgelehnt = await (await admin.SendenAsync($"{A}/einsaetze", start)).LesenAsync<EinsatzKurzDto>();
        var lageA = await (await admin.HolenAsync($"{A}/einsaetze/{abgelehnt.Id}")).LesenAsync<EinsatzLageDto>();
        Assert.Equal("foederation.gruppe_verboten", Assert.Single(lageA.Gemeinsam!.Organisationen).Fehler);
        var optionA = konfigA.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{A}/einsaetze/{abgelehnt.Id}/annehmen", new AnnehmenAnfrage(optionA, true))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{A}/einsaetze/{abgelehnt.Id}/beenden", new { })).StatusCode);

        // PO-04, PO-05: nur Gruppen des Partners gewählt → verknüpfter Einsatz bei B.
        var einsatzA = await (await admin.SendenAsync($"{A}/einsaetze", start with { Partner = [new PartnerAuswahl(partnerB.Id, [frei.Id])] })).LesenAsync<EinsatzKurzDto>();
        lageA = await (await admin.HolenAsync($"{A}/einsaetze/{einsatzA.Id}")).LesenAsync<EinsatzLageDto>();
        Assert.True(lageA.Gemeinsam!.Gastgeber);
        var org = Assert.Single(lageA.Gemeinsam.Organisationen);
        Assert.Equal("Partner Zwei", org.Name);
        Assert.Null(org.Fehler);
        Assert.False(lageA.Einsatz.AlleAufgeboten);

        var einsaetzeB = await (await admin.HolenAsync($"{B}/einsaetze")).LesenAsync<IReadOnlyList<EinsatzKurzDto>>();
        var einsatzB = Assert.Single(einsaetzeB, e => e.Meldung == "Gemeinsam an der Aare" && e.Beendet is null);
        Assert.Equal(typB, einsatzB.EinsatztypId);
        var lageB = await (await admin.HolenAsync($"{B}/einsaetze/{einsatzB.Id}")).LesenAsync<EinsatzLageDto>();
        Assert.False(lageB.Gemeinsam!.Gastgeber);
        Assert.Contains(lageB.Gemeinsam.Organisationen, o => o.Gastgeber && o.Name == "Partner Eins");
        Assert.Equal([frei.Id], lageB.Einsatz.Gruppen);

        // PO-09: gemeinsamer Kanal in beide Richtungen.
        var optionB = konfigB.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{A}/einsaetze/{einsatzA.Id}/annehmen", new AnnehmenAnfrage(optionA, true))).EnsureSuccessStatusCode();
        (await admin.SendenAsync($"{B}/einsaetze/{einsatzB.Id}/annehmen", new AnnehmenAnfrage(optionB, true))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await admin.SendenAsync($"{A}/einsaetze/{einsatzA.Id}/gemeinsam/nachrichten", new GemeinsamNachrichtAnfrage("Hallo Zwei"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.SendenAsync($"{B}/einsaetze/{einsatzB.Id}/gemeinsam/nachrichten", new GemeinsamNachrichtAnfrage("Hallo Eins"))).StatusCode);
        Assert.Equal("nachricht.text_ungueltig", await (await admin.SendenAsync($"{B}/einsaetze/{einsatzB.Id}/gemeinsam/nachrichten", new GemeinsamNachrichtAnfrage(" "))).CodeAsync());

        lageA = await (await admin.HolenAsync($"{A}/einsaetze/{einsatzA.Id}")).LesenAsync<EinsatzLageDto>();
        lageB = await (await admin.HolenAsync($"{B}/einsaetze/{einsatzB.Id}")).LesenAsync<EinsatzLageDto>();
        Assert.Equal(["Hallo Zwei", "Hallo Eins"], lageA.Gemeinsam!.Nachrichten.Select(n => n.Text));
        Assert.Equal(["Hallo Zwei", "Hallo Eins"], lageB.Gemeinsam!.Nachrichten.Select(n => n.Text));
        Assert.True(lageA.Gemeinsam.Nachrichten[0].Eigene);
        Assert.False(lageA.Gemeinsam.Nachrichten[1].Eigene);
        Assert.Equal("Partnerorganisation Zwei", lageA.Gemeinsam.Nachrichten[1].Organisation);
        Assert.True(lageB.Gemeinsam.DarfSchreiben);
        var log = await (await admin.HolenAsync($"{B}/einsaetze/{einsatzB.Id}/log")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("jmsg", log, StringComparison.Ordinal);

        // PO-06, PO-07: Lage der Partner nur lesend auf der Karte.
        (await admin.SendenAsync($"{A}/einsaetze/{einsatzA.Id}/markierungen", new MarkierungAnfrage(Lageform.Punkt, "Treffpunkt", "#ff0000", null, [[47.0, 8.0]]))).EnsureSuccessStatusCode();
        var partnerlageB = await (await admin.HolenAsync($"{B}/einsaetze/{einsatzB.Id}/gemeinsam/lage")).LesenAsync<IReadOnlyList<PartnerlageDto>>();
        var vonA = Assert.Single(partnerlageB);
        Assert.Null(vonA.Fehler);
        Assert.Contains(vonA.Markierungen, m => m.Name == "Treffpunkt" && m.Form == "Punkt");
        Assert.NotEmpty(vonA.Einsatzkraefte);
        var partnerlageA = await (await admin.HolenAsync($"{A}/einsaetze/{einsatzA.Id}/gemeinsam/lage")).LesenAsync<IReadOnlyList<PartnerlageDto>>();
        Assert.Equal("Partnerorganisation Zwei", Assert.Single(partnerlageA).Organisation);
        Assert.Single(partnerlageA[0].Einsatzkraefte);

        // PO-08: Rettlinge sind geteilt; Änderungen des Partners erscheinen mit Herkunft im Einsatzlog.
        var rettling = await (await admin.SendenAsync($"{A}/einsaetze/{einsatzA.Id}/rettlinge", new RettlingAnfrage("Anna", null))).LesenAsync<RettlingDto>();
        lageB = await (await admin.HolenAsync($"{B}/einsaetze/{einsatzB.Id}")).LesenAsync<EinsatzLageDto>();
        var rettlingB = Assert.Single(lageB.Rettlinge);
        Assert.Equal("Anna", rettlingB.Name);
        (await admin.ErsetzenAsync($"{B}/einsaetze/{einsatzB.Id}/rettlinge/{rettlingB.Id}/fundort", new OrtAnfrage(47.1, 8.1))).EnsureSuccessStatusCode();
        lageA = await (await admin.HolenAsync($"{A}/einsaetze/{einsatzA.Id}")).LesenAsync<EinsatzLageDto>();
        var rettlingA = Assert.Single(lageA.Rettlinge, r => r.Id == rettling.Id);
        Assert.Equal(47.1, rettlingA.Breite);
        var logA = await (await admin.HolenAsync($"{A}/einsaetze/{einsatzA.Id}/log")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("(Partnerorganisation Zwei)", logA, StringComparison.Ordinal);

        // PO-09: gemeinsame Konferenz – ohne eingerichtetes LiveKit bei keiner Organisation gibt es keinen Zugang.
        var konferenzA = await admin.SendenAsync($"{A}/einsaetze/{einsatzA.Id}/funk/konferenz/gemeinsam", new { });
        Assert.Equal(HttpStatusCode.Forbidden, konferenzA.StatusCode);
        Assert.Contains("funk.konferenz_aus", await konferenzA.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.SendenAsync($"{B}/einsaetze/{einsatzB.Id}/funk/konferenz/gemeinsam", new { })).StatusCode);

        // PO-09: Das Ende der auslösenden Organisation beendet den verknüpften Einsatz.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{A}/einsaetze/{einsatzA.Id}/beenden", new { })).StatusCode);
        lageB = await (await admin.HolenAsync($"{B}/einsaetze/{einsatzB.Id}")).LesenAsync<EinsatzLageDto>();
        Assert.NotNull(lageB.Einsatz.Beendet);
        Assert.NotNull(lageB.Gemeinsam!.Beendet);
        Assert.False(lageB.Gemeinsam.DarfSchreiben);
        lageA = await (await admin.HolenAsync($"{A}/einsaetze/{einsatzA.Id}")).LesenAsync<EinsatzLageDto>();
        Assert.NotNull(lageA.Gemeinsam!.Beendet);
    }

    [Fact]
    public async Task Partner_aufbieten_nur_mit_Recht_alle_aufzubieten()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var konfig = await (await admin.HolenAsync($"{A}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfig.Einsatztypen.Single(t => t.Name == "Einsatz").Id;

        // Unbekannter Partner: abgelehnt.
        var start = new EinsatzStartenAnfrage(typ, "Ohne Partner", null, null, null, true, null, null, [new PartnerAuswahl(Guid.NewGuid(), [Guid.NewGuid()])]);
        Assert.Equal("einsatz.partner_ungueltig", await (await admin.SendenAsync($"{A}/einsaetze", start)).CodeAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.HolenAsync($"{A}/einsatztypen/{typ}/aufgebot/partner")).StatusCode);
    }
}
