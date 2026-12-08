using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.Kommunikation.Application;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Infrastructure.Dienste;

/// <summary>Verwaltung von LiveKit über die Twirp-API (RoomService).</summary>
internal sealed partial class LivekitServer(IHttpClientFactory fabrik, TimeProvider zeit, ILogger<LivekitServer> log) : ILivekitServer
{
    public const string HttpClientName = "livekit";

    public async Task<string?> PruefenAsync(Medienzugang zugang, CancellationToken ct)
    {
        try
        {
            using var antwort = await SendenAsync(zugang, "ListRooms", null, new { }, ct);
            return antwort.IsSuccessStatusCode ? null
                : antwort.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden ? "funk.medien_anmeldung" : "funk.medien_fehler";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            LogFehler(log, ex.GetType().Name);
            return "funk.medien_verbindung";
        }
    }

    public async Task<bool> SprechenAsync(Medienzugang zugang, string raum, string identitaet, bool sprechen, CancellationToken ct)
    {
        try
        {
            var inhalt = new
            {
                room = raum,
                identity = identitaet,
                permission = new { canSubscribe = true, canPublish = sprechen, canPublishData = true, canPublishSources = sprechen ? new[] { 2 } : [] },
            };
            using var antwort = await SendenAsync(zugang, "UpdateParticipant", raum, inhalt, ct);
            return antwort.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            LogFehler(log, ex.GetType().Name);
            return false;
        }
    }

    private async Task<HttpResponseMessage> SendenAsync(Medienzugang zugang, string methode, string? raum, object inhalt, CancellationToken ct)
    {
        var basis = zugang.Url.TrimEnd('/');
        if (basis.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
        {
            basis = "https://" + basis[6..];
        }

        using var anfrage = new HttpRequestMessage(HttpMethod.Post, $"{basis}/twirp/livekit.RoomService/{methode}") { Content = JsonContent.Create(inhalt) };
        anfrage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", LivekitToken.Verwaltung(zugang.Schluessel, zugang.Geheimnis, raum, zeit.GetUtcNow()));
        return await fabrik.CreateClient(HttpClientName).SendAsync(anfrage, ct);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "LiveKit nicht erreichbar ({Art})")]
    private static partial void LogFehler(ILogger logger, string art);
}

/// <summary>Transkription über eine OpenAI-kompatible Schnittstelle (…/audio/transcriptions).</summary>
internal sealed partial class Transkriptionsdienst(IHttpClientFactory fabrik, ILogger<Transkriptionsdienst> log) : ITranskription
{
    public const string HttpClientName = "transkription";

    public async Task<string?> TranskribierenAsync(Transkriptionszugang zugang, byte[] audio, string format, CancellationToken ct)
    {
        try
        {
            using var inhalt = new MultipartFormDataContent();
            var datei = new ByteArrayContent(audio);
            datei.Headers.ContentType = new MediaTypeHeaderValue(format);
            inhalt.Add(datei, "file", "durchsage." + Endung(format));
            inhalt.Add(new StringContent(zugang.Modell), "model");
            using var anfrage = new HttpRequestMessage(HttpMethod.Post, zugang.Url.TrimEnd('/') + "/audio/transcriptions") { Content = inhalt };
            if (!string.IsNullOrEmpty(zugang.Schluessel))
            {
                anfrage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", zugang.Schluessel);
            }

            using var antwort = await fabrik.CreateClient(HttpClientName).SendAsync(anfrage, ct);
            if (!antwort.IsSuccessStatusCode)
            {
                LogFehler(log, ((int)antwort.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture));
                return null;
            }

            using var json = await JsonDocument.ParseAsync(await antwort.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            return json.RootElement.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? string.Empty : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogFehler(log, ex.GetType().Name);
            return null;
        }
    }

    private static string Endung(string format) => format switch
    {
        "audio/ogg" => "ogg",
        "audio/mp4" or "audio/m4a" => "m4a",
        "audio/aac" => "aac",
        "audio/mpeg" => "mp3",
        "audio/wav" => "wav",
        _ => "webm",
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Transkription fehlgeschlagen ({Grund})")]
    private static partial void LogFehler(ILogger logger, string grund);
}

/// <summary>Warteschlange der Transkriptionen; verarbeitet im Hintergrund je Auftrag im Mandanten der Durchsage.</summary>
internal sealed partial class Transkriptionsauftraege(IServiceScopeFactory scopes, ILogger<Transkriptionsauftraege> log) : BackgroundService, ITranskriptionsauftraege
{
    private readonly Channel<(MandantId Mandant, string Verbindung, Guid Durchsage)> _kanal =
        Channel.CreateBounded<(MandantId, string, Guid)>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest });

    public void Einreihen(MandantId mandant, string verbindungsname, Guid durchsageId) => _kanal.Writer.TryWrite((mandant, verbindungsname, durchsageId));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (mandant, verbindung, durchsage) in _kanal.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                scope.ServiceProvider.GetRequiredService<IMandantKontextSetzen>().Setzen(mandant, verbindung);
                await scope.ServiceProvider.GetRequiredService<Transkribierer>().AusfuehrenAsync(durchsage, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFehler(log, ex.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Transkription im Hintergrund fehlgeschlagen ({Art})")]
    private static partial void LogFehler(ILogger logger, string art);
}
