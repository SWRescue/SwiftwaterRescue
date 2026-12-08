using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Planungen.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 8: Planungen (Übungen) über die API mit SQL Server.</summary>
public sealed class PlanungenTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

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

    private static PlanungAnfrage Anfrage(Guid typ, Guid leitung, DateTimeOffset beginn) =>
        new("Nachtübung Aare", "Übung: Besammlung Bootshaus", typ, [leitung], null, null, false, true, beginn, beginn.AddHours(3), "Bootshaus", "Trockenanzug mitnehmen", true, true, null, null, true);

    [Fact]
    public async Task Anmeldung_Start_durch_Uebungsleitung_Sperre_und_Zuruecksetzen()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var uebung = konfiguration.Einsatztypen.Single(t => t.Name == "Übung").Id;
        var einsatz = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        var (leiter, leiterId) = await MitgliedAsync("leiter1");
        var (helfer, _) = await MitgliedAsync("helfer1");
        var (fremd, _) = await MitgliedAsync("absage1");
        var beginn = DateTimeOffset.UtcNow.AddDays(2);

        var auswahl = await (await admin.HolenAsync($"{Org}/verwaltung/planungen/auswahl")).LesenAsync<PlanungsauswahlDto>();
        Assert.Contains(auswahl.Typen, t => t.Id == uebung);
        Assert.DoesNotContain(auswahl.Typen, t => t.Id == einsatz);

        var falsch = await admin.SendenAsync($"{Org}/verwaltung/planungen", Anfrage(einsatz, leiterId, beginn));
        Assert.Equal("planungen.typ", await falsch.CodeAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await helfer.HolenAsync($"{Org}/verwaltung/planungen")).StatusCode);

        var p = await (await admin.SendenAsync($"{Org}/verwaltung/planungen", Anfrage(uebung, leiterId, beginn))).LesenAsync<PlanungDto>();

        // UE-07/UE-08: Übungsplan für alle, ohne Aufgebotsmeldung; anmelden und abmelden mit Bemerkung.
        var plan = await (await helfer.HolenAsync($"{Org}/planungen")).LesenAsync<MeinePlanungenDto>();
        Assert.Empty(plan.Startbar);
        var eintrag = Assert.Single(plan.Plan, e => e.Id == p.Id);
        Assert.True(eintrag.Anmeldung is { Offen: true, Darf: true, Liste: null });
        (await helfer.ErsetzenAsync($"{Org}/planungen/{p.Id}/anmeldung", new PlanungsanmeldungAnfrage(true, null))).EnsureSuccessStatusCode();
        (await fremd.ErsetzenAsync($"{Org}/planungen/{p.Id}/anmeldung", new PlanungsanmeldungAnfrage(false, "Ferien"))).EnsureSuccessStatusCode();

        // UE-04: Die Übungsleitung sieht die Planung zum Starten und die Antworten mit Namen.
        plan = await (await leiter.HolenAsync($"{Org}/planungen")).LesenAsync<MeinePlanungenDto>();
        Assert.Contains(plan.Startbar, s => s.Id == p.Id);
        var stand = plan.Plan.Single(e => e.Id == p.Id).Anmeldung!;
        Assert.Equal((1, 1), (stand.Ja, stand.Nein));
        Assert.Contains(stand.Liste!, a => a.Bemerkung == "Ferien" && !a.Teilnahme);

        Assert.Equal(HttpStatusCode.NotFound, (await helfer.SendenAsync($"{Org}/planungen/{p.Id}/start", new { })).StatusCode);
        var gestartet = await (await leiter.SendenAsync($"{Org}/planungen/{p.Id}/start", new { })).LesenAsync<PlanungGestartetDto>();

        // UE-09: Alarmiert sind die Angemeldeten; UE-05: Die Übungsleitung leitet ohne Teilnahme.
        Assert.Contains(await (await helfer.HolenAsync($"{Org}/einsaetze")).LesenAsync<List<EinsatzKurzDto>>(), e => e.Id == gestartet.EinsatzId && e.Aufgeboten);
        Assert.DoesNotContain(await (await fremd.HolenAsync($"{Org}/einsaetze")).LesenAsync<List<EinsatzKurzDto>>(), e => e.Id == gestartet.EinsatzId && e.Aufgeboten);
        var lage = await (await leiter.HolenAsync($"{Org}/einsaetze/{gestartet.EinsatzId}")).LesenAsync<EinsatzLageDto>();
        Assert.True(lage.Ich.Leitung);
        Assert.False(lage.Ich.Teilnehmend);

        // UE-06: gestartet gesperrt, Zurücksetzen erst nach dem Ende.
        Assert.Equal("planungen.gestartet", await (await admin.ErsetzenAsync($"{Org}/verwaltung/planungen/{p.Id}", Anfrage(uebung, leiterId, beginn))).CodeAsync());
        Assert.Equal("planungen.laeuft", await (await admin.SendenAsync($"{Org}/verwaltung/planungen/{p.Id}/zuruecksetzen", new { })).CodeAsync());
        var kopie = await (await admin.SendenAsync($"{Org}/verwaltung/planungen/{p.Id}/kopie", new { })).LesenAsync<PlanungDto>();
        Assert.False(kopie.Daten.ImPlan);
        Assert.Null(kopie.EinsatzId);

        (await leiter.SendenAsync($"{Org}/einsaetze/{gestartet.EinsatzId}/beenden", new { })).EnsureSuccessStatusCode();
        var zurueck = await (await admin.SendenAsync($"{Org}/verwaltung/planungen/{p.Id}/zuruecksetzen", new { })).LesenAsync<PlanungDto>();
        Assert.Null(zurueck.EinsatzId);
        Assert.Empty(zurueck.Anmeldungen);
    }

    [Fact]
    public async Task Uebungselemente_von_Hand_und_automatisch_freigeben()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var uebung = konfiguration.Einsatztypen.Single(t => t.Name == "Übung").Id;
        var (leiter, leiterId) = await MitgliedAsync("leiter2");
        var (helfer, helferId) = await MitgliedAsync("helfer2");
        var p = await (await admin.SendenAsync($"{Org}/verwaltung/planungen", new PlanungAnfrage(
            "Elemente", "Übung: Besammlung", uebung, [leiterId], null, [helferId], false, false, null, null, null, null, false, true, null, null, false))).LesenAsync<PlanungDto>();
        var url = $"{Org}/verwaltung/planungen/{p.Id}/elemente";
        async Task<UebungselementDto> NeuAsync(UebungselementAnfrage a) => await (await admin.SendenAsync(url, a)).LesenAsync<UebungselementDto>();

        var pls = await NeuAsync(new("pls", 47.05, 8.3, 10, 0, "Person in der Reuss gesichtet", null, null, null, null, null, null, null));
        var rettling = await NeuAsync(new("rettling", 47.04, 8.31, 5, null, null, null, "Anna", "rote Jacke", null, null, null, null));
        var sichtung = await NeuAsync(new("sichtung", 47.03, 8.32, null, 0, null, rettling.Id, null, null, null, null, null, null));
        var posten = await NeuAsync(new("extern", 47.02, 8.33, null, null, null, null, "Posten Brücke", null, "PB", "#00aa00", null, null));
        var weg = await NeuAsync(new("extern_weg", null, null, null, null, null, posten.Id, null, null, null, null, null, null));
        Assert.Equal(HttpStatusCode.Forbidden, (await helfer.HolenAsync(url)).StatusCode);

        var start = await (await leiter.SendenAsync($"{Org}/planungen/{p.Id}/start", new { })).LesenAsync<PlanungGestartetDto>();
        var stand = $"{Org}/einsaetze/{start.EinsatzId}/uebung";

        // UE-03: Die Abfrage einer beliebigen Person gibt fällige Elemente frei; die Elemente sieht nur die Übungsleitung.
        var fuerHelfer = await (await helfer.HolenAsync(stand)).LesenAsync<UebungsstandDto>();
        Assert.True(fuerHelfer is { Uebung: true, Leitung: false, PlanungId: null });
        Assert.Empty(fuerHelfer.Elemente);
        var fuerLeiter = await (await leiter.HolenAsync(stand)).LesenAsync<UebungsstandDto>();
        Assert.Equal("Elemente", fuerLeiter.Titel);
        Assert.NotNull(fuerLeiter.Elemente.Single(e => e.Id == pls.Id).Freigegeben);
        Assert.Null(fuerLeiter.Elemente.Single(e => e.Id == sichtung.Id).Freigegeben);

        var lagebild = await (await helfer.HolenAsync($"{Org}/einsaetze/{start.EinsatzId}/lagebild")).LesenAsync<LagebildDto>();
        Assert.Equal(47.05, lagebild.Pls!.Breite, 4);
        var lage = await (await leiter.HolenAsync($"{Org}/einsaetze/{start.EinsatzId}")).LesenAsync<EinsatzLageDto>();
        Assert.Contains(lage.Nachrichten, n => n.Text == "Person in der Reuss gesichtet" && n.KontoId == leiterId);

        // Freigabe von Hand nur durch die Übungsleitung; Bezüge zuerst.
        string Freigabe(Guid id) => $"{stand}/elemente/{id}/freigabe";
        Assert.Equal("planungen.keine_uebungsleitung", await (await helfer.SendenAsync(Freigabe(rettling.Id), new ElementfreigabeAnfrage(null, null))).CodeAsync());
        Assert.Equal("planungen.bezug_offen", await (await leiter.SendenAsync(Freigabe(weg.Id), new ElementfreigabeAnfrage(null, null))).CodeAsync());
        (await leiter.SendenAsync(Freigabe(rettling.Id), new ElementfreigabeAnfrage(null, null))).EnsureSuccessStatusCode();
        Assert.Equal("planungen.element_freigegeben", await (await leiter.SendenAsync(Freigabe(rettling.Id), new ElementfreigabeAnfrage(null, null))).CodeAsync());

        // Die Sichtung folgt bei der nächsten Abfrage und verschiebt den PLS des Rettlings.
        await helfer.HolenAsync(stand);
        lage = await (await helfer.HolenAsync($"{Org}/einsaetze/{start.EinsatzId}")).LesenAsync<EinsatzLageDto>();
        var anna = Assert.Single(lage.Rettlinge);
        Assert.Equal("Anna", anna.Name);
        lagebild = await (await helfer.HolenAsync($"{Org}/einsaetze/{start.EinsatzId}/lagebild")).LesenAsync<LagebildDto>();
        Assert.Equal(47.03, Assert.Single(lagebild.RettlingPls).Breite, 4);

        (await leiter.SendenAsync(Freigabe(posten.Id), new ElementfreigabeAnfrage(null, null))).EnsureSuccessStatusCode();
        lage = await (await helfer.HolenAsync($"{Org}/einsaetze/{start.EinsatzId}")).LesenAsync<EinsatzLageDto>();
        Assert.Contains(lage.Externe, x => x.Name == "Posten Brücke");
        (await leiter.SendenAsync(Freigabe(weg.Id), new ElementfreigabeAnfrage(null, null))).EnsureSuccessStatusCode();
        lage = await (await helfer.HolenAsync($"{Org}/einsaetze/{start.EinsatzId}")).LesenAsync<EinsatzLageDto>();
        Assert.DoesNotContain(lage.Externe, x => x.Name == "Posten Brücke");

        // Freigegebene Elemente sind gesperrt; nach dem Ende setzt «Zurücksetzen» alle wieder auf offen.
        Assert.Equal("planungen.element_freigegeben", await (await admin.DeleteAsync(new Uri($"{url}/{pls.Id}", UriKind.Relative), TestContext.Current.CancellationToken)).CodeAsync());
        (await leiter.SendenAsync($"{Org}/einsaetze/{start.EinsatzId}/beenden", new { })).EnsureSuccessStatusCode();
        (await admin.SendenAsync($"{Org}/verwaltung/planungen/{p.Id}/zuruecksetzen", new { })).EnsureSuccessStatusCode();
        Assert.All(await (await admin.HolenAsync(url)).LesenAsync<List<UebungselementDto>>(), e => Assert.Null(e.Freigegeben));
    }
}
