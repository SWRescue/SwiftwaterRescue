using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Swiftwater.Plattform.Contracts;

namespace Swiftwater.Api.IntegrationTests;

public sealed class ApiTests(WebApplicationFactory<Program> fabrik) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = fabrik.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_antwortet_mit_200()
    {
        var antwort = await _client.GetAsync(new Uri("/api/health", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
    }

    [Fact]
    public async Task Systeminfo_ist_ohne_Anmeldung_abrufbar()
    {
        var info = await _client.GetFromJsonAsync<SysteminfoDto>(new Uri("/api/plattform/systeminfo", UriKind.Relative), Ct);

        Assert.NotNull(info);
        Assert.Equal("Swiftwater Rescue", info.Name);
        Assert.Contains("de", info.Sprachen);
        Assert.DoesNotContain("+", info.Version, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unbekannte_API_Route_ergibt_404_als_ProblemDetails()
    {
        var antwort = await _client.GetAsync(new Uri("/api/gibt-es-nicht", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NotFound, antwort.StatusCode);
        Assert.Equal("application/problem+json", antwort.Content.Headers.ContentType?.MediaType);
        var problem = await antwort.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(404, problem?.Status);
    }

    [Fact]
    public async Task OpenApi_Vertrag_ist_abrufbar()
    {
        var antwort = await _client.GetAsync(new Uri("/api/openapi/v1.json", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        var inhalt = await antwort.Content.ReadAsStringAsync(Ct);
        Assert.Contains("SysteminfoAbfragen", inhalt, StringComparison.Ordinal);
    }
}
