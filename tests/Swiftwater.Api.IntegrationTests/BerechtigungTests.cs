using System.Net;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Plattform.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Mitglieder, Rollen, Rechte, Passwortwechsel, Zwei-Faktor-Anmeldung und Plattform-Administration.</summary>
public sealed class BerechtigungTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    /// <summary>Neues Mitglied mit vorläufigem Passwort, das es beim ersten Anmelden ersetzt.</summary>
    private async Task<(HttpClient Client, MitgliedDto Mitglied, string Passwort)> MitgliedAsync(string name, params Guid[] rollen)
    {
        var admin = await AdminAsync();
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage(name, name, null, "Vorlaeufig-2026!", rollen))).LesenAsync<MitgliedDto>();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(name, "Vorlaeufig-2026!"));
        var passwort = "Eigenes-" + name + "-2026!";
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", passwort))).EnsureSuccessStatusCode();
        return (api.Mit(await _client.AnmeldenAsync(name, passwort)), mitglied, passwort);
    }

    /// <summary>Neue Organisation mit Systemadministration, die ihr vorläufiges Passwort schon ersetzt hat.</summary>
    private async Task<HttpClient> OrganisationAsync(string kennung)
    {
        var plattform = await AdminAsync();
        (await plattform.SendenAsync("/api/plattform/mandanten", new MandantAnlegenAnfrage(kennung, kennung))).EnsureSuccessStatusCode();
        var admin = await (await plattform.SendenAsync($"/api/plattform/mandanten/{kennung}/systemadministratoren",
            new SystemadministratorAnfrage(kennung + "-admin", null, null, "Vorlaeufig-2026!"))).LesenAsync<MitgliedDto>();
        Assert.True(admin.PasswortWechselNoetig);
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(kennung + "-admin", "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", kennung + "-Admin-2026!"))).EnsureSuccessStatusCode();
        return api.Mit(await _client.AnmeldenAsync(kennung + "-admin", kennung + "-Admin-2026!"));
    }

    private async Task<RolleDto> RolleAsync(string name, params string[] rechte) =>
        await (await (await AdminAsync()).SendenAsync($"{Org}/rollen", new RolleSpeichernAnfrage(name, rechte, false))).LesenAsync<RolleDto>();

    [Fact]
    public async Task Vorlaeufiges_Passwort_erlaubt_nur_Konto_Endpunkte()
    {
        var admin = await AdminAsync();
        await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage("neu", "Neu", null, "Vorlaeufig-2026!", []));
        var client = api.Mit(await _client.AnmeldenAsync("neu", "Vorlaeufig-2026!"));

        var ich = await (await client.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>();
        var rechte = await client.HolenAsync($"{Org}/meine-rechte");

        Assert.True(ich.PasswortWechselNoetig);
        Assert.Equal(HttpStatusCode.Forbidden, rechte.StatusCode);
        Assert.Equal("konto.passwort_wechsel_noetig", await rechte.CodeAsync());
    }

    [Fact]
    public async Task Mitglied_ohne_Recht_erhaelt_403_mit_Code()
    {
        var (client, _, _) = await MitgliedAsync("ohnerecht");

        var rechte = await (await client.HolenAsync($"{Org}/meine-rechte")).LesenAsync<MeineRechteDto>();
        var mitglieder = await client.HolenAsync($"{Org}/mitglieder");

        Assert.Empty(rechte.Rechte);
        Assert.Equal(HttpStatusCode.Forbidden, mitglieder.StatusCode);
        Assert.Equal("berechtigung.fehlt", await mitglieder.CodeAsync());
    }

    [Fact]
    public async Task Rechte_gelten_sofort_nach_der_Zuweisung()
    {
        var rolle = await RolleAsync("Benutzer", Rechte.BenutzerVerwalten);
        var (client, mitglied, _) = await MitgliedAsync("sofort");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.HolenAsync($"{Org}/mitglieder")).StatusCode);

        (await (await AdminAsync()).ErsetzenAsync($"{Org}/mitglieder/{mitglied.KontoId}/rollen", new RollenZuweisenAnfrage([rolle.Id]))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await client.HolenAsync($"{Org}/mitglieder")).StatusCode);
    }

    [Fact]
    public async Task Niemand_vergibt_mehr_Rechte_als_er_selbst_hat()
    {
        var benutzer = await RolleAsync("Nur Benutzer", Rechte.BenutzerVerwalten);
        var mehr = await RolleAsync("Mehr", Rechte.BenutzerVerwalten, Rechte.AlleEinsaetzeAuswerten);
        var (client, mitglied, _) = await MitgliedAsync("be04", benutzer.Id);

        var antwort = await client.ErsetzenAsync($"{Org}/mitglieder/{mitglied.KontoId}/rollen", new RollenZuweisenAnfrage([benutzer.Id, mehr.Id]));

        Assert.Equal(HttpStatusCode.Forbidden, antwort.StatusCode);
        Assert.Equal("rolle.rechte_zu_hoch", await antwort.CodeAsync());
    }

    [Fact]
    public async Task Konto_einer_anderen_Organisation_wird_nur_eingeladen()
    {
        var andere = await OrganisationAsync("andere");
        var (client, _, _) = await MitgliedAsync("doppelt");

        var einladung = await (await andere.SendenAsync("/api/t/andere/mitglieder", new MitgliedAufnehmenAnfrage("doppelt", null, null, null, []))).LesenAsync<MitgliedDto>();
        var vorher = await client.HolenAsync("/api/t/andere/meine-rechte");
        (await client.SendenAsync("/api/konto/einladungen/andere?annehmen=true", new { })).EnsureSuccessStatusCode();
        var nachher = await client.HolenAsync("/api/t/andere/meine-rechte");

        Assert.True(einladung.Eingeladen);
        Assert.Equal("mandant.kein_mitglied", await vorher.CodeAsync());
        Assert.Equal(HttpStatusCode.OK, nachher.StatusCode);
    }

    [Fact]
    public async Task Zwei_Faktor_einrichten_und_mit_Wiederherstellungscode_anmelden()
    {
        var (client, _, passwort) = await MitgliedAsync("totp");

        var codes = await ZweiFaktorEinrichtenAsync(client, passwort);

        var schritt1 = await (await _client.AnmeldenRohAsync("totp", passwort)).LesenAsync<AnmeldungDto>();
        var falsch = await _client.SendenAsync("/api/konto/anmelden/zwei-faktor", new ZweiFaktorAnmeldenAnfrage(schritt1.ZweiFaktorVorgang!, "000000"));
        var richtig = await _client.SendenAsync("/api/konto/anmelden/zwei-faktor", new ZweiFaktorAnmeldenAnfrage(schritt1.ZweiFaktorVorgang!, codes.Codes[0]));

        Assert.Equal(10, codes.Codes.Count);
        Assert.Null(schritt1.Token);
        Assert.Equal("zwei_faktor.code_falsch", await falsch.CodeAsync());
        Assert.Equal(HttpStatusCode.OK, richtig.StatusCode);
    }

    [Fact]
    public async Task Organisation_kann_die_Zwei_Faktor_Anmeldung_verlangen()
    {
        // Eigene Organisation: Die Pflicht soll die übrigen Tests nicht betreffen.
        var admin = await OrganisationAsync("pflicht");
        (await admin.SendenAsync("/api/t/pflicht/mitglieder", new MitgliedAufnehmenAnfrage("pflicht-mitglied", null, null, "Pflicht-Mitglied-2026!", []))).EnsureSuccessStatusCode();
        var richtlinie = await (await admin.HolenAsync("/api/t/pflicht/richtlinie")).LesenAsync<RichtlinieDto>();

        var ohneEigene = await admin.ErsetzenAsync("/api/t/pflicht/richtlinie", richtlinie with { ZweiFaktorVerlangt = true });
        await ZweiFaktorEinrichtenAsync(admin, "pflicht-Admin-2026!");
        var mitEigener = await admin.ErsetzenAsync("/api/t/pflicht/richtlinie", richtlinie with { ZweiFaktorVerlangt = true });
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync("pflicht-mitglied", "Pflicht-Mitglied-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Pflicht-Mitglied-2026!", "Pflicht-Eigenes-2026!"))).EnsureSuccessStatusCode();
        var mitglied = api.Mit(await _client.AnmeldenAsync("pflicht-mitglied", "Pflicht-Eigenes-2026!"));
        var antwort = await mitglied.HolenAsync("/api/t/pflicht/meine-rechte");

        Assert.Equal("richtlinie.zwei_faktor_selbst_noetig", await ohneEigene.CodeAsync());
        Assert.Equal(HttpStatusCode.OK, mitEigener.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, antwort.StatusCode);
        Assert.Equal("konto.zwei_faktor_noetig", await antwort.CodeAsync());
    }

    private static async Task<WiederherstellungscodesDto> ZweiFaktorEinrichtenAsync(HttpClient client, string passwort)
    {
        var schluessel = await (await client.SendenAsync("/api/konto/zwei-faktor/einrichten", new ZweiFaktorEinrichtenAnfrage(passwort))).LesenAsync<ZweiFaktorSchluesselDto>();
        var code = Totp.Code(Totp.AusBase32(schluessel.Schluessel), Totp.Schritt(DateTimeOffset.UtcNow));
        return await (await client.SendenAsync("/api/konto/zwei-faktor/bestaetigen", new ZweiFaktorBestaetigenAnfrage(code))).LesenAsync<WiederherstellungscodesDto>();
    }

    [Fact]
    public async Task Nur_die_Plattform_Administration_verwaltet_Organisationen()
    {
        var (client, _, _) = await MitgliedAsync("keinplattform");

        var mitglied = await client.HolenAsync("/api/plattform/mandanten");
        var admin = await (await AdminAsync()).HolenAsync("/api/plattform/mandanten");

        Assert.Equal(HttpStatusCode.Forbidden, mitglied.StatusCode);
        Assert.Contains(await admin.LesenAsync<IReadOnlyList<MandantDto>>(), m => m.Kennung == SwiftwaterApi.TestMandant);
    }

    [Fact]
    public async Task Zuruecksetzen_beendet_die_Sitzungen_des_Mitglieds()
    {
        var (client, mitglied, _) = await MitgliedAsync("reset");

        (await (await AdminAsync()).SendenAsync($"{Org}/mitglieder/{mitglied.KontoId}/passwort", new PasswortZuruecksetzenAnfrage("Neu-Vorlaeufig-2026!"))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.HolenAsync("/api/konto/ich")).StatusCode);
    }

    [Fact]
    public async Task Passwortwechsel_meldet_andere_Geraete_ab_ausser_dem_eigenen()
    {
        var (hier, _, passwort) = await MitgliedAsync("geraete");
        var dort = await _client.AnmeldenAsync("geraete", passwort);

        (await hier.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage(passwort, "Geraete-Neu-2026!"))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await hier.HolenAsync("/api/konto/ich")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendenAsync("/api/konto/erneuern", new ErneuernAnfrage(dort.Erneuerungstoken))).StatusCode);
    }

    [Fact]
    public async Task Passwortwechsel_ohne_Abmelden_laesst_andere_Geraete_angemeldet()
    {
        var (hier, _, passwort) = await MitgliedAsync("bleiben");
        var dort = await _client.AnmeldenAsync("bleiben", passwort);

        (await hier.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage(passwort, "Bleiben-Neu-2026!", AndereAbmelden: false))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await _client.SendenAsync("/api/konto/erneuern", new ErneuernAnfrage(dort.Erneuerungstoken))).StatusCode);
    }
}
