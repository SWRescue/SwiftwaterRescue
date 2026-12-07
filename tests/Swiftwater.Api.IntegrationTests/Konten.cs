using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Swiftwater.Identitaet.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Hilfen für angemeldete Anfragen.</summary>
internal static class Konten
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Uri U(string pfad) => new(pfad, UriKind.Relative);

    public static async Task<HttpResponseMessage> AnmeldenRohAsync(this HttpClient client, string name, string passwort) =>
        await client.PostAsJsonAsync(U("/api/konto/anmelden"), new AnmeldenAnfrage(name, passwort, GeraeteartDto.Browser, "Test", null), Json, Ct);

    public static async Task<TokenDto> AnmeldenAsync(this HttpClient client, string name, string passwort)
    {
        var antwort = await client.AnmeldenRohAsync(name, passwort);
        antwort.EnsureSuccessStatusCode();
        var anmeldung = await antwort.Content.ReadFromJsonAsync<AnmeldungDto>(Json, Ct);
        return anmeldung!.Token ?? throw new InvalidOperationException("Zwei-Faktor-Anmeldung verlangt.");
    }

    public static HttpClient Mit(this SwiftwaterApi api, TokenDto token)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Zugriffstoken);
        return client;
    }

    public static async Task<T> LesenAsync<T>(this HttpResponseMessage antwort)
    {
        antwort.EnsureSuccessStatusCode();
        return (await antwort.Content.ReadFromJsonAsync<T>(Json, Ct))!;
    }

    public static async Task<string?> CodeAsync(this HttpResponseMessage antwort)
    {
        var problem = await antwort.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        return problem?.Extensions.TryGetValue("code", out var code) == true ? code?.ToString() : null;
    }

    public static Task<HttpResponseMessage> SendenAsync<T>(this HttpClient client, string pfad, T daten) =>
        client.PostAsJsonAsync(U(pfad), daten, Json, Ct);

    public static Task<HttpResponseMessage> ErsetzenAsync<T>(this HttpClient client, string pfad, T daten) =>
        client.PutAsJsonAsync(U(pfad), daten, Json, Ct);

    public static Task<HttpResponseMessage> HolenAsync(this HttpClient client, string pfad) => client.GetAsync(U(pfad), Ct);
}
