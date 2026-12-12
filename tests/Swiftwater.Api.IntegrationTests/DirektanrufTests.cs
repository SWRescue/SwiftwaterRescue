using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 11r: Direktanruf (EK-10) über die API mit SQL Server.</summary>
public sealed class DirektanrufTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private async Task<(HttpClient Client, Guid KontoId)> MitgliedAsync(HttpClient admin, string name)
    {
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage(name, name, null, "Vorlaeufig-2026!", null))).LesenAsync<MitgliedDto>();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(name, "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-" + name + "-2026!"))).EnsureSuccessStatusCode();
        return (api.Mit(await _client.AnmeldenAsync(name, "Eigenes-" + name + "-2026!")), mitglied.KontoId);
    }

    private static async Task<EinsatzLageDto> LageAsync(HttpClient client, Guid id) =>
        await (await client.HolenAsync($"{Org}/einsaetze/{id}")).LesenAsync<EinsatzLageDto>();

    [Fact]
    public async Task Nummern_nur_mit_Freigabe_und_Teilnahme()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var adminId = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;
        var (person, personId) = await MitgliedAsync(admin, "Carla Anruf");

        // Standard: nichts anzeigen, selbst pflegen erlaubt
        var regel = await (await admin.HolenAsync($"{Org}/direktanruf")).LesenAsync<DirektanrufDto>();
        Assert.Equal(new DirektanrufDto(false, true, true, false), regel);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/direktanruf")).StatusCode);

        var telefon = await (await person.ErsetzenAsync($"{Org}/mein-telefon", new TelefonAnfrage("  079 123  45 67 "))).LesenAsync<TelefonDto>();
        Assert.Equal("079 123 45 67", telefon.Telefon);
        Assert.Equal("telefon.ungueltig", await (await person.ErsetzenAsync($"{Org}/mein-telefon", new TelefonAnfrage("ruf mich an"))).CodeAsync());

        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        var koordinator = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        var direkt = konfiguration.Einrueckoptionen.Single(o => o.Code == "direct").Id;
        var gruppe = await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Anruf", null, false, true, [adminId, personId]))).LesenAsync<GruppeDto>();
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ.Id, "Anruf", null, [gruppe.Id], null, false, null, true))).LesenAsync<EinsatzKurzDto>();

        // Ohne Teilnahme: keine Nummern
        (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(direkt, true))).EnsureSuccessStatusCode();
        regel = await (await admin.ErsetzenAsync($"{Org}/direktanruf", new DirektanrufDto(true, true, true, false))).LesenAsync<DirektanrufDto>();
        Assert.True(regel.Anzeigen);
        var lage = await LageAsync(admin, einsatz.Id);
        Assert.All(lage.Einsatzkraefte, k => Assert.Null(k.Telefon));
        Assert.False(lage.Anrufen);

        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(koordinator, true))).EnsureSuccessStatusCode();
        lage = await LageAsync(admin, einsatz.Id);
        Assert.Equal("079 123 45 67", lage.Einsatzkraefte.Single(k => k.KontoId == personId).Telefon);
        Assert.True(lage.Anrufen);

        // Nur die Verwaltung pflegt die Nummer
        (await admin.ErsetzenAsync($"{Org}/direktanruf", new DirektanrufDto(true, false, false, true))).EnsureSuccessStatusCode();
        Assert.Equal("telefon.nur_verwaltung", await (await person.ErsetzenAsync($"{Org}/mein-telefon", new TelefonAnfrage("0791112233"))).CodeAsync());
        Assert.False((await (await person.HolenAsync($"{Org}/mein-telefon")).LesenAsync<TelefonDto>()).Selbst);
        (await admin.ErsetzenAsync($"{Org}/mitglieder/{adminId}/telefon", new TelefonAnfrage("+41 31 000 00 00"))).EnsureSuccessStatusCode();
        var mitglieder = await (await admin.HolenAsync($"{Org}/mitglieder")).LesenAsync<List<MitgliedDto>>();
        Assert.Equal("+41 31 000 00 00", mitglieder.Single(m => m.KontoId == adminId).Telefon);

        // Nur für die Einsatzleitung: die Person ohne Leitungsrechte sieht keine Nummer
        lage = await LageAsync(person, einsatz.Id);
        Assert.All(lage.Einsatzkraefte, k => Assert.Null(k.Telefon));
        lage = await LageAsync(admin, einsatz.Id);
        Assert.NotNull(lage.Einsatzkraefte.Single(k => k.KontoId == personId).Telefon);
        Assert.Null(lage.Einsatzkraefte.Single(k => k.KontoId == adminId).Telefon);
        Assert.False(lage.Anrufen);
    }
}
