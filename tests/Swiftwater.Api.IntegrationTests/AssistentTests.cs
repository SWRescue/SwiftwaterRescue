using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Assistent.Application;
using Swiftwater.Assistent.Contracts;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Die API mit einem Ersatz für das Sprachmodell: Es gibt keinen Aufruf ins Internet.</summary>
public sealed class AssistentApi(SqlServerContainer sql) : SwiftwaterApi(sql)
{
    public ErsatzSprachmodell Modell { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s => s.AddSingleton<ISprachmodell>(Modell));
    }
}

/// <summary>Merkt sich die letzte Anfrage und antwortet fest.</summary>
public sealed class ErsatzSprachmodell : ISprachmodell
{
    public string? System { get; private set; }

    public string? Daten { get; private set; }

    public Task<Sprachantwort> FragenAsync(Sprachzugang zugang, string system, IReadOnlyList<Sprachnachricht> nachrichten, CancellationToken ct)
    {
        System = system;
        Daten = nachrichten[^1].Text;
        return Task.FromResult(new Sprachantwort(true, "Lage ruhig.", null, 10, 3));
    }
}

/// <summary>Etappe 10c: AI-Assistent über die API (Einstellungen, Freigaben, Anfrage, Verbrauch, Rechtliches).</summary>
public sealed class AssistentTests(AssistentApi api) : IClassFixture<AssistentApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task Einrichten_fragen_und_Verbrauch_sehen()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var url = $"{Org}/verwaltung/assistent";

        // Ohne Einrichtung: Standard-Freigaben, nicht bereit, Test meldet «nicht eingerichtet».
        var verwaltung = await (await admin.HolenAsync(url)).LesenAsync<AssistentVerwaltungDto>();
        Assert.True(verwaltung.Standard);
        Assert.NotEmpty(verwaltung.Freigaben);
        Assert.False(verwaltung.Einstellungen.Bereit);
        Assert.Equal("assistent.nicht_eingerichtet", await (await admin.SendenAsync($"{url}/test", new { })).CodeAsync());

        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Person in der Aare", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();

        var anfrage = new AssistentAnfrageDto(Assistentfunktionen.Lage, einsatz.Id, false, null, null, null, null, false, "de");
        Assert.Equal("assistent.nicht_bereit", await (await admin.SendenAsync($"{Org}/assistent/fragen", anfrage)).CodeAsync());

        // Einrichten: Der Schlüssel kommt nie zurück.
        var daten = new AssistentSpeichernDto(true, "openai", "https://llm.example.ch/v1", "modell-1", "geheim-123", 60, 2000, 50, 10, verwaltung.Freigaben,
            [new AssistentdatenschutzDto(typ, true, true)]);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync(url, daten)).StatusCode);
        var text = await (await admin.HolenAsync(url)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("geheim-123", text, StringComparison.Ordinal);
        verwaltung = await (await admin.HolenAsync(url)).LesenAsync<AssistentVerwaltungDto>();
        Assert.True(verwaltung.Einstellungen.Bereit);
        Assert.True(verwaltung.Einstellungen.SchluesselGesetzt);

        var modi = await (await admin.HolenAsync($"{Org}/assistent/modi?einsatz={einsatz.Id}")).LesenAsync<AssistentModiDto>();
        Assert.Equal(Assistentmodus.AufAbruf, modi.Modi[Assistentfunktionen.Lage]);

        // Anfrage: Daten pseudonymisiert, Antwort als Vorschlag.
        var antwort = await (await admin.SendenAsync($"{Org}/assistent/fragen", anfrage)).LesenAsync<AssistentAntwortDto>();
        Assert.Equal("Lage ruhig.", antwort.Text);
        Assert.True(antwort.Anonymisiert);
        Assert.Contains("Person in der Aare", api.Modell.Daten, StringComparison.Ordinal);
        Assert.Contains("\"person\":\"Person 1\"", api.Modell.Daten, StringComparison.Ordinal);
        Assert.Contains("Koordinator KP Rück", api.Modell.Daten, StringComparison.Ordinal);

        // Eigene Wahl «Aus» sperrt die Funktion für diese Person.
        var wahl = new AssistentWahlDto(new Dictionary<string, Assistentmodus> { [Assistentfunktionen.Lage] = Assistentmodus.Aus });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/assistent/wahl", wahl)).StatusCode);
        Assert.Equal("assistent.aus", await (await admin.SendenAsync($"{Org}/assistent/fragen", anfrage)).CodeAsync());

        var verbrauch = await (await admin.HolenAsync($"{url}/verbrauch")).LesenAsync<AssistentverbrauchDto>();
        Assert.Equal(1, verbrauch.Heute);
        Assert.Equal(13, verbrauch.Funktionen.Single(f => f.Funktion == Assistentfunktionen.Lage).Tokens30);

        // AI-07: Der Anbieter erscheint unter Rechtliches, ohne Schlüssel.
        var seite = await (await _client.HolenAsync($"{Org}/rechtliches")).LesenAsync<RechtlicheSeiteDto>();
        Assert.Contains(seite.Quellen, q => q.Bereich == "ai" && q.Link == "https://llm.example.ch");

        // Verwaltung nur mit dem Recht «cfg_ai».
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.HolenAsync(url)).StatusCode);
    }
}
