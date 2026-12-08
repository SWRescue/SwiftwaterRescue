using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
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
}
