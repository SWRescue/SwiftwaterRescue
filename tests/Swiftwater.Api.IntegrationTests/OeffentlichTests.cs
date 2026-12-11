using System.Net;
using System.Net.Http.Json;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Planungen.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 10a: öffentliche Ansicht (OE-01 bis OE-05) über die API mit SQL Server.</summary>
public sealed class OeffentlichTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;

    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, Guid KontoId)> MitgliedAsync(HttpClient admin, string name)
    {
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage(name, name, null, "Vorlaeufig-2026!", null))).LesenAsync<MitgliedDto>();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(name, "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-" + name + "-2026!"))).EnsureSuccessStatusCode();
        return (api.Mit(await _client.AnmeldenAsync(name, "Eigenes-" + name + "-2026!")), mitglied.KontoId);
    }

    [Fact]
    public async Task Einschalten_anonym_zeigen_ausschalten()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var adminId = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;
        var (person, personId) = await MitgliedAsync(admin, "Otto Oeffentlich");
        var gruppe = await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Öffentlich", null, false, true, [adminId, personId]))).LesenAsync<GruppeDto>();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator");
        var helfen = konfiguration.Einrueckoptionen.First(o => o.Kategorie == typ.Kategorie && o.Aktiv && o.StandortTeilen && !o.Leitungsrechte);
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ.Id, "Person in der Aare", null, [gruppe.Id], null, false, null, true))).LesenAsync<EinsatzKurzDto>();
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option.Id, true))).EnsureSuccessStatusCode();
        (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(helfen.Id, true))).EnsureSuccessStatusCode();
        (await admin.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/pls", new PlsAnfrage(46.95, 7.45, null))).EnsureSuccessStatusCode();
        var url = $"{Org}/einsaetze/{einsatz.Id}/oeffentlich";

        // OE-01: nur die Einsatzleitung
        Assert.Equal(HttpStatusCode.Forbidden, (await person.ErsetzenAsync(url, new OeffentlichAnfrage(true))).StatusCode);
        Assert.False((await (await admin.HolenAsync(url)).LesenAsync<OeffentlichDto>()).Ein);
        var an = await (await admin.ErsetzenAsync(url, new OeffentlichAnfrage(true))).LesenAsync<OeffentlichDto>();
        Assert.True(an is { Ein: true, Anonym: true, Log: true });
        Assert.Matches("^[0-9a-f]{32}$", an.Token!);
        Assert.Equal(an.Token, (await (await admin.HolenAsync(url)).LesenAsync<OeffentlichDto>()).Token);

        // OE-02, OE-03: ohne Anmeldung, ohne Namen und Benutzer-IDs
        var gast = api.CreateClient();
        var antwort = await gast.GetAsync($"{Org}/oeffentlich/{an.Token}", Ct);
        var text = await antwort.Content.ReadAsStringAsync(Ct);
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        Assert.DoesNotContain("Otto", text);
        Assert.DoesNotContain(personId.ToString(), text);
        Assert.DoesNotContain(adminId.ToString(), text);
        var ansicht = (await antwort.Content.ReadFromJsonAsync<OeffentlicheAnsichtDto>(Ct))!;
        Assert.Equal("laeuft", ansicht.Zustand);
        Assert.Equal(2, ansicht.Lage!.Einsatzkraefte.Count);
        Assert.Empty(ansicht.Lage.Nachrichten);
        Assert.Contains(ansicht.Log!, l => l.Art == "oeffentlich_ein");
        Assert.All(ansicht.Log!, l => Assert.Null(l.KontoId));
        var bild = await (await gast.GetAsync($"{Org}/oeffentlich/{an.Token}/lagebild", Ct)).Content.ReadFromJsonAsync<OeffentlichesLagebildDto>(Ct);
        Assert.Equal(46.95, bild!.Lagebild.Pls!.Breite);

        // mit Namen, ohne Log
        (await admin.ErsetzenAsync(url, new OeffentlichAnfrage(true, false, false))).EnsureSuccessStatusCode();
        ansicht = (await gast.GetFromJsonAsync<OeffentlicheAnsichtDto>($"{Org}/oeffentlich/{an.Token}", Ct))!;
        Assert.Contains(ansicht.Lage!.Einsatzkraefte, k => k.Name == "Otto Oeffentlich");
        Assert.Null(ansicht.Log);

        // OE-01: Ausschalten macht den Link ungültig
        (await admin.ErsetzenAsync(url, new OeffentlichAnfrage(false))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await gast.GetAsync($"{Org}/oeffentlich/{an.Token}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await gast.GetAsync($"{Org}/oeffentlich/{an.Token}/lagebild", Ct)).StatusCode);

        // OE-05: nach dem Ende nur «beendet»
        var neu = await (await admin.ErsetzenAsync(url, new OeffentlichAnfrage(true))).LesenAsync<OeffentlichDto>();
        Assert.NotEqual(an.Token, neu.Token);
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).EnsureSuccessStatusCode();
        ansicht = (await gast.GetFromJsonAsync<OeffentlicheAnsichtDto>($"{Org}/oeffentlich/{neu.Token}", Ct))!;
        Assert.Equal("beendet", ansicht.Zustand);
        Assert.Null(ansicht.Lage);
        Assert.Equal(HttpStatusCode.NotFound, (await gast.GetAsync($"{Org}/oeffentlich/{neu.Token}/lagebild", Ct)).StatusCode);
    }

    [Fact]
    public async Task Planung_wartet_bis_zum_Start()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var adminId = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var uebung = konfiguration.Einsatztypen.Single(t => t.Name == "Übung").Id;
        var (_, helferId) = await MitgliedAsync(admin, "Hanna Helfer");
        var p = await (await admin.SendenAsync($"{Org}/verwaltung/planungen", new PlanungAnfrage(
            "Öffentliche Übung", "Übung: Besammlung", uebung, [adminId], null, [helferId], false, false, null, null, null, null, false, true, null, null, false))).LesenAsync<PlanungDto>();
        var link = await (await admin.ErsetzenAsync($"{Org}/verwaltung/planungen/{p.Id}/oeffentlich", new OeffentlichAnfrage(true))).LesenAsync<OeffentlichDto>();

        var gast = api.CreateClient();
        var ansicht = (await gast.GetFromJsonAsync<OeffentlicheAnsichtDto>($"{Org}/oeffentlich/{link.Token}", Ct))!;
        Assert.Equal("wartet", ansicht.Zustand);
        Assert.Equal("Öffentliche Übung", ansicht.Titel);
        Assert.Null(ansicht.Meldung);

        var gestartet = await (await admin.SendenAsync($"{Org}/planungen/{p.Id}/start", new { })).LesenAsync<PlanungGestartetDto>();
        ansicht = (await gast.GetFromJsonAsync<OeffentlicheAnsichtDto>($"{Org}/oeffentlich/{link.Token}", Ct))!;
        Assert.Equal("laeuft", ansicht.Zustand);
        Assert.Equal(link.Token, (await (await admin.HolenAsync($"{Org}/einsaetze/{gestartet.EinsatzId}/oeffentlich")).LesenAsync<OeffentlichDto>()).Token);
        Assert.Equal("planungen.gestartet", await (await admin.ErsetzenAsync($"{Org}/verwaltung/planungen/{p.Id}/oeffentlich", new OeffentlichAnfrage(false))).CodeAsync());
    }
}
