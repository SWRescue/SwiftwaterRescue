using System.Net;
using Swiftwater.Identitaet.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Anmelden, Erneuern, Abmelden und Sperren (KO-01, KO-05, KO-07, KO-12, KO-13).</summary>
public sealed class AnmeldungTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task Ohne_Anmeldung_ergibt_401_mit_Code()
    {
        var antwort = await _client.HolenAsync("/api/konto/ich");

        Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
        Assert.Equal("anmeldung.noetig", await antwort.CodeAsync());
    }

    [Fact]
    public async Task Start_Konto_meldet_sich_an_und_sieht_seine_Organisation()
    {
        var token = await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort);

        var ich = await (await api.Mit(token).HolenAsync("/api/konto/ich")).LesenAsync<IchDto>();

        Assert.True(ich.IstPlattformAdministrator);
        Assert.False(ich.PasswortWechselNoetig);
        Assert.Contains(ich.Organisationen, o => o.Kennung == SwiftwaterApi.TestMandant && !o.Eingeladen);
    }

    [Fact]
    public async Task Anmeldename_ohne_Gross_und_Kleinschreibung()
    {
        var token = await _client.AnmeldenAsync(SwiftwaterApi.Admin.ToUpperInvariant(), SwiftwaterApi.AdminPasswort);

        Assert.NotEmpty(token.Zugriffstoken);
    }

    [Fact]
    public async Task Falsches_Passwort_und_unbekanntes_Konto_ergeben_dieselbe_Antwort()
    {
        var falsch = await _client.AnmeldenRohAsync(SwiftwaterApi.Admin, "falsch-falsch");
        var unbekannt = await _client.AnmeldenRohAsync("gibt-es-nicht", "falsch-falsch");

        Assert.Equal(HttpStatusCode.Unauthorized, falsch.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unbekannt.StatusCode);
        Assert.Equal("anmeldung.fehlgeschlagen", await falsch.CodeAsync());
        Assert.Equal("anmeldung.fehlgeschlagen", await unbekannt.CodeAsync());
    }

    [Fact]
    public async Task Erneuern_ersetzt_das_Token_und_ein_zweites_Erneuern_mit_dem_alten_ist_ein_Konflikt()
    {
        var token = await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort);

        var neu = await (await _client.SendenAsync("/api/konto/erneuern", new ErneuernAnfrage(token.Erneuerungstoken))).LesenAsync<TokenDto>();
        var nochmals = await _client.SendenAsync("/api/konto/erneuern", new ErneuernAnfrage(token.Erneuerungstoken));

        Assert.NotEqual(token.Erneuerungstoken, neu.Erneuerungstoken);
        Assert.Equal(token.SitzungId, neu.SitzungId);
        Assert.Equal(HttpStatusCode.Conflict, nochmals.StatusCode);
        Assert.Equal("sitzung.bereits_erneuert", await nochmals.CodeAsync());
        Assert.Equal(HttpStatusCode.OK, (await api.Mit(neu).HolenAsync("/api/konto/ich")).StatusCode);
    }

    [Fact]
    public async Task Abmelden_beendet_die_Sitzung_sofort()
    {
        var token = await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort);
        var client = api.Mit(token);

        var abmelden = await client.SendenAsync("/api/konto/abmelden", new { });
        var danach = await client.HolenAsync("/api/konto/ich");
        var erneuern = await _client.SendenAsync("/api/konto/erneuern", new ErneuernAnfrage(token.Erneuerungstoken));

        Assert.Equal(HttpStatusCode.NoContent, abmelden.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, danach.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, erneuern.StatusCode);
    }

    [Fact]
    public async Task Nach_fuenf_Fehlversuchen_ist_das_Konto_gesperrt()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        await admin.SendenAsync($"/api/t/{SwiftwaterApi.TestMandant}/mitglieder", new MitgliedAufnehmenAnfrage("sperre", "Sperre", null, "Sperre-Test-2026!", []));

        for (var i = 0; i < 5; i++)
        {
            await _client.AnmeldenRohAsync("sperre", "falsch-falsch");
        }

        var richtig = await _client.AnmeldenRohAsync("sperre", "Sperre-Test-2026!");

        Assert.Equal(HttpStatusCode.TooManyRequests, richtig.StatusCode);
        Assert.Equal("anmeldung.gesperrt", await richtig.CodeAsync());
    }

    [Fact]
    public async Task Passwort_vergessen_antwortet_immer_gleich()
    {
        var bekannt = await _client.SendenAsync("/api/konto/passwort-vergessen", new PasswortVergessenAnfrage(SwiftwaterApi.Admin));
        var unbekannt = await _client.SendenAsync("/api/konto/passwort-vergessen", new PasswortVergessenAnfrage("niemand"));

        Assert.Equal(HttpStatusCode.NoContent, bekannt.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unbekannt.StatusCode);
    }
}
