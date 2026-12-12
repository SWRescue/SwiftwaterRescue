using System.Net;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 3: Einsatztypen, Funktionen, Einrückoptionen, Spezialrollen und Vorlagen Externe.</summary>
public sealed class EinsatzkonfigurationTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private static readonly string[] FunkUndFahrzeuge = ["voice", "veh"];
    private static readonly string[] Notruf = ["sos"];
    private static readonly string[] Unbekannt = ["fliegen"];
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private async Task<HttpClient> MitgliedAsync(string name, params Guid[] rollen)
    {
        var admin = await AdminAsync();
        (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage(name, name, null, "Vorlaeufig-2026!", rollen))).EnsureSuccessStatusCode();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(name, "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-" + name + "-2026!"))).EnsureSuccessStatusCode();
        return api.Mit(await _client.AnmeldenAsync(name, "Eigenes-" + name + "-2026!"));
    }

    private async Task<RolleDto> RolleAsync(string name, params string[] rechte) =>
        await (await (await AdminAsync()).SendenAsync($"{Org}/rollen", new RolleSpeichernAnfrage(name, rechte, false))).LesenAsync<RolleDto>();

    private static EinsatztypSpeichernAnfrage Typ(string name, string kategorie = "Primaer", Guid? vorlage = null, IReadOnlyList<Guid>? startrollen = null) =>
        new(name, "#336699", kategorie, "Hoch", null, null, false, true, false, false, false, false, "Optional", null, null, null, null, startrollen, true, vorlage);

    [Fact]
    public async Task Startwerte_beim_ersten_Abruf_und_nur_mit_Recht()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();

        Assert.Contains(konfiguration.Einsatztypen, t => t.Name == "Einsatz" && t.Alarmstufe == "Kritisch");
        Assert.Contains(konfiguration.Einsatztypen, t => t.Name == "Übung" && t.Planungen);
        Assert.Contains(konfiguration.Einrueckoptionen, o => o.Code == "coordinator" && o.Leitungsrechte && !o.StandortTeilen);
        Assert.Contains(konfiguration.Spezialrollen, r => r.Name == "Einsatzleitung" && r.Leitung);
        Assert.Equal("horn2", konfiguration.Einstellungen.StandardTon);
        Assert.Contains("voice", konfiguration.Funktionen);

        var mitglied = await MitgliedAsync("ohnerecht");
        Assert.Equal(HttpStatusCode.Forbidden, (await mitglied.HolenAsync($"{Org}/einsatzkonfiguration")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await mitglied.SendenAsync($"{Org}/einsatztypen", Typ("Verboten"))).StatusCode);

        // Die Einsatz-App sieht die aktiven Typen; ohne Startrolle darf die Person nicht starten, die Systemadministration immer.
        var fuerMitglied = await (await mitglied.HolenAsync($"{Org}/einsatztypen")).LesenAsync<List<EinsatztypKurzDto>>();
        Assert.All(fuerMitglied, t => Assert.False(t.DarfStarten));
        var fuerAdmin = await (await admin.HolenAsync($"{Org}/einsatztypen")).LesenAsync<List<EinsatztypKurzDto>>();
        Assert.All(fuerAdmin, t => Assert.True(t.DarfStarten));
    }

    [Fact]
    public async Task Einsatztyp_mit_Vorlage_und_Startrolle()
    {
        var admin = await AdminAsync();
        var rolle = await RolleAsync("Pikett");
        var mitglied = await MitgliedAsync("pikett", rolle.Id);
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var einsatz = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        (await admin.ErsetzenAsync($"{Org}/einsatztypen/{einsatz.Id}/funktionen", FunkUndFahrzeuge)).EnsureSuccessStatusCode();

        var neu = await (await admin.SendenAsync($"{Org}/einsatztypen", Typ("Pikett-Einsatz", vorlage: einsatz.Id, startrollen: [rolle.Id]))).LesenAsync<EinsatztypDto>();
        Assert.Equal(["voice", "veh"], neu.FunktionenAus);
        Assert.Equal("Kein", neu.Bezug);
        Assert.Equal("horn2", neu.WirksamerTon);

        var typen = await (await mitglied.HolenAsync($"{Org}/einsatztypen")).LesenAsync<List<EinsatztypKurzDto>>();
        var kurz = Assert.Single(typen, t => t.Id == neu.Id);
        Assert.True(kurz.DarfStarten);
        Assert.DoesNotContain("voice", kurz.Funktionen);
        Assert.Contains("msg", kurz.Funktionen);

        Assert.Equal(HttpStatusCode.Conflict, (await admin.SendenAsync($"{Org}/einsatztypen", Typ("pikett-einsatz"))).StatusCode);
        Assert.Equal("einsatztyp.rolle_unbekannt", await (await admin.SendenAsync($"{Org}/einsatztypen", Typ("Fremd", startrollen: [Guid.NewGuid()]))).CodeAsync());
        Assert.Equal("einsatzkonfiguration.wert_ungueltig", await (await admin.SendenAsync($"{Org}/einsatztypen", Typ("Zahl", kategorie: "1"))).CodeAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Konten.U($"{Org}/einsatztypen/{neu.Id}"), Ct)).StatusCode);
        typen = await (await mitglied.HolenAsync($"{Org}/einsatztypen")).LesenAsync<List<EinsatztypKurzDto>>();
        Assert.DoesNotContain(typen, t => t.Id == neu.Id);
    }

    [Fact]
    public async Task Funktionen_mit_eigenem_Recht()
    {
        var admin = await AdminAsync();
        var rolle = await RolleAsync("Funktionen", Rechte.FunktionenEinstellen);
        var client = await MitgliedAsync("funktionen", rolle.Id);
        var typ = (await (await client.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>()).Einsatztypen[0];

        Assert.Equal(HttpStatusCode.OK, (await client.ErsetzenAsync($"{Org}/einsatztypen/{typ.Id}/funktionen", Notruf)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.ErsetzenAsync($"{Org}/einsatztypen/{typ.Id}/funktionen", Unbekannt)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.ErsetzenAsync($"{Org}/einsatztypen/{typ.Id}", Typ("Umbenannt"))).StatusCode);
        (await admin.ErsetzenAsync($"{Org}/einsatztypen/{typ.Id}/funktionen", Array.Empty<string>())).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Je_Kategorie_bleibt_eine_Einrueckoption_aktiv()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var frei = konfiguration.Einrueckoptionen.Where(o => o.Kategorie == "FreiesEreignis").ToList();

        foreach (var option in frei.Skip(1))
        {
            (await admin.ErsetzenAsync($"{Org}/einrueckoptionen/{option.Id}", new EinrueckoptionSpeichernAnfrage(option.Name, option.Kategorie, option.StandortTeilen, option.Leitungsrechte, option.Zaehlt, false))).EnsureSuccessStatusCode();
        }

        var letzte = frei[0];
        Assert.Equal("einrueckoption.letzte_aktive", await (await admin.ErsetzenAsync($"{Org}/einrueckoptionen/{letzte.Id}", new EinrueckoptionSpeichernAnfrage(letzte.Name, "FreiesEreignis", true, false, true, false))).CodeAsync());

        var neu = await (await admin.SendenAsync($"{Org}/einrueckoptionen", new EinrueckoptionSpeichernAnfrage("Boot", "FreiesEreignis", true, false, true, true))).LesenAsync<EinrueckoptionDto>();
        Assert.StartsWith("m_", neu.Code, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await admin.ErsetzenAsync($"{Org}/einrueckoptionen/{letzte.Id}", new EinrueckoptionSpeichernAnfrage(letzte.Name, "FreiesEreignis", true, false, true, false))).StatusCode);
    }

    [Fact]
    public async Task Deaktivierte_Spezialrolle_endgueltig_loeschen()
    {
        var admin = await AdminAsync();
        var rolle = await (await admin.SendenAsync($"{Org}/spezialrollen", new SpezialrolleSpeichernAnfrage("Alt", "#334455", "Primaer", false, false, true, true, true))).LesenAsync<SpezialrolleDto>();
        Assert.Equal("spezialrolle.erst_deaktivieren", await (await admin.DeleteAsync(Konten.U($"{Org}/spezialrollen/{rolle.Id}"), Ct)).CodeAsync());

        (await admin.ErsetzenAsync($"{Org}/spezialrollen/{rolle.Id}", new SpezialrolleSpeichernAnfrage("Alt", "#334455", "Primaer", false, false, true, true, false))).EnsureSuccessStatusCode();
        var einstellen = await RolleAsync("Einstellen", Rechte.EinsatzEinstellen);
        var ohne = await MitgliedAsync("ohnepurge", einstellen.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await ohne.DeleteAsync(Konten.U($"{Org}/spezialrollen/{rolle.Id}"), Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Konten.U($"{Org}/spezialrollen/{rolle.Id}"), Ct)).StatusCode);
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        Assert.DoesNotContain(konfiguration.Spezialrollen, r => r.Id == rolle.Id);
    }

    [Fact]
    public async Task Spezialrollen_und_Vorlagen_Externe()
    {
        var admin = await AdminAsync();
        var rolle = await (await admin.SendenAsync($"{Org}/spezialrollen", new SpezialrolleSpeichernAnfrage("Taucher", "#00AA00", "Primaer", false, false, true, false, true))).LesenAsync<SpezialrolleDto>();
        Assert.Equal("#00aa00", rolle.Farbe);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/spezialrollen", new SpezialrolleSpeichernAnfrage("Rot", "red", "Primaer", false, false, true, true, true))).StatusCode);

        var vorlage = await (await admin.SendenAsync($"{Org}/vorlagen-externe", new VorlageExterneSpeichernAnfrage("Seepolizei", "Boot", rolle.Id, "SP", "#112233", 47.05, 8.3, true))).LesenAsync<VorlageExterneDto>();
        Assert.Equal(rolle.Id, vorlage.SpezialrolleId);

        // Übungsleitung liest die Vorlagen, ändert sie aber nicht.
        var uebungsrolle = await RolleAsync("Übungsleitung", Rechte.UebungenVorbereiten);
        var uebung = await MitgliedAsync("uebungsleitung", uebungsrolle.Id);
        Assert.Contains(await (await uebung.HolenAsync($"{Org}/vorlagen-externe")).LesenAsync<List<VorlageExterneDto>>(), v => v.Id == vorlage.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await uebung.DeleteAsync(Konten.U($"{Org}/vorlagen-externe/{vorlage.Id}"), Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Konten.U($"{Org}/vorlagen-externe/{vorlage.Id}"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Einstellungen_verlangen_bekannten_Ton()
    {
        var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/einsatzeinstellungen", new EinsatzeinstellungenDto("trompete", true, false))).StatusCode);
        var gespeichert = await (await admin.ErsetzenAsync($"{Org}/einsatzeinstellungen", new EinsatzeinstellungenDto("siren_water", false, true))).LesenAsync<EinsatzeinstellungenDto>();
        Assert.Equal("siren_water", gespeichert.StandardTon);
        (await admin.ErsetzenAsync($"{Org}/einsatzeinstellungen", new EinsatzeinstellungenDto("horn2", true, false))).EnsureSuccessStatusCode();
    }
}
