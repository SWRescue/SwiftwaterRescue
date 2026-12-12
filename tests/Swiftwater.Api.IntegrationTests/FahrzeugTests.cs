using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Mittel.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 11k: Fahrzeuge, Mängel, Sichtungen der App und Verbund über die API mit SQL Server.</summary>
public sealed class FahrzeugTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private static async Task<Guid> EinsatzAsync(HttpClient admin)
    {
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Fahrzeuge", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();
        return einsatz.Id;
    }

    [Fact]
    public async Task Verwaltung_Sichtung_Verbund_und_Maengel()
    {
        var admin = await AdminAsync();
        var v = await (await admin.HolenAsync($"{Org}/verwaltung/fahrzeuge")).LesenAsync<FahrzeugverwaltungDto>();
        Assert.Equal(3, v.Arten.Count);
        var anhaengerArt = v.Arten.Single(a => a.Name == "Anhänger").Id;
        var bootArt = v.Arten.Single(a => a.Name == "Boot").Id;

        var anh = await (await admin.SendenAsync($"{Org}/verwaltung/fahrzeuge", new FahrzeugAnfrage("Anhänger 1", null, anhaengerArt, "A1", "#555555", null, 1, 1, null, 0, null))).LesenAsync<FahrzeugDto>();
        var boot = await (await admin.SendenAsync($"{Org}/verwaltung/fahrzeuge", new FahrzeugAnfrage("Boot 1", null, bootArt, "B1", "#1565c0", null, 1, 2, null, 0, null))).LesenAsync<FahrzeugDto>();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.SendenAsync($"{Org}/verwaltung/fahrzeuge", new FahrzeugAnfrage("Boot 2", null, bootArt, null, "#1565c0", null, 1, 2, null, 0, null))).StatusCode);
        // Ohne «Endgültig löschen» bleibt eine Art mit Fahrzeugen stehen (BE-13).
        var karte = await (await admin.SendenAsync($"{Org}/rollen", new RolleSpeichernAnfrage("Karte", [Rechte.KarteEinstellen], false))).LesenAsync<RolleDto>();
        await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage("kartenpflege", "Kartenpflege", null, "Vorlaeufig-2026!", [karte.Id]));
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync("kartenpflege", "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-karte-2026!"))).EnsureSuccessStatusCode();
        var kartenpflege = api.Mit(await _client.AnmeldenAsync("kartenpflege", "Eigenes-karte-2026!"));
        Assert.Equal(HttpStatusCode.Conflict, (await kartenpflege.DeleteAsync(new Uri($"{Org}/verwaltung/fahrzeugarten/{bootArt}", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);

        var konfig = await (await admin.HolenAsync($"{Org}/fahrzeuge/beacons")).LesenAsync<BeaconkonfigurationDto>();
        Assert.Equal(2, konfig.Fahrzeuge.Count);
        var uuid = v.Einstellungen.StandardUuid;

        var id = await EinsatzAsync(admin);
        var meldung = new FahrzeugsichtungAnfrage(id, 46.95, 7.44, 5, [new BeaconsichtungDto(uuid, 1, 1, -60, 90), new BeaconsichtungDto(uuid, 1, 2, -50, 15)]);
        var r = await (await admin.SendenAsync($"{Org}/fahrzeuge/sichtungen", meldung)).LesenAsync<FahrzeugsichtungErgebnisDto>();
        Assert.Equal(2, r.Uebernommen.Count);
        Assert.Null(r.ImFahrzeug); // auf dem Anhänger ist niemand an Bord

        var lage = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/fahrzeuge")).LesenAsync<FahrzeugeDto>();
        Assert.True(lage.Sichtbar);
        var b = lage.Fahrzeuge.Single(f => f.Id == boot.Id);
        Assert.Equal(anh.Id, b.TraegerId);
        Assert.Equal(15, b.BatterieProzent);
        Assert.Empty(b.AnBord);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/fahrzeuge/{boot.Id}/traeger", new FahrzeugTraegerAnfrage(null))).StatusCode);
        r = await (await admin.SendenAsync($"{Org}/fahrzeuge/sichtungen", meldung with { Beacons = [new BeaconsichtungDto(uuid, 1, 2, -45, 15)] })).LesenAsync<FahrzeugsichtungErgebnisDto>();
        Assert.Equal(boot.Id, r.ImFahrzeug);
        lage = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/fahrzeuge")).LesenAsync<FahrzeugeDto>();
        Assert.Null(lage.Fahrzeuge.Single(f => f.Id == boot.Id).TraegerId);
        Assert.Single(lage.Fahrzeuge.Single(f => f.Id == boot.Id).AnBord);
        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/log")).LesenAsync<List<EinsatzlogDto>>();
        foreach (var art in new[] { "fz_gesehen", "fz_verladen", "fz_abgeladen" })
        {
            Assert.Contains(log, l => l.Art == art);
        }

        var mangel = await (await admin.SendenAsync($"{Org}/verwaltung/maengel", new FahrzeugmangelAnfrage(boot.Id, "Leck am Bug", true))).LesenAsync<MangelDto>();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/maengel/fahrzeuge/{boot.Id}/bereitschaft", new FahrzeugBereitschaftAnfrage("Leck"))).StatusCode);
        lage = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/fahrzeuge")).LesenAsync<FahrzeugeDto>();
        b = lage.Fahrzeuge.Single(f => f.Id == boot.Id);
        Assert.Equal("Leck", b.NichtEinsatzbereit);
        Assert.Contains("Leck am Bug", b.Maengel);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/verwaltung/maengel/{mangel.Id}/behoben", new MangelBehebenAnfrage("geflickt"))).StatusCode);
        var liste = await (await admin.HolenAsync($"{Org}/verwaltung/maengel")).LesenAsync<MaengellisteDto>();
        Assert.NotNull(liste.Maengel.Single(m => m.Id == mangel.Id).Behoben);
    }

    [Fact]
    public async Task Ohne_Anmeldung_verboten()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(new Uri($"{Org}/verwaltung/fahrzeuge", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
    }
}
