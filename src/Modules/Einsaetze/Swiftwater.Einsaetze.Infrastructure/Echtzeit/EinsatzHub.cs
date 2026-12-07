using System.Security.Claims;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;

namespace Swiftwater.Einsaetze.Infrastructure.Echtzeit;

/// <summary>
/// Echtzeitkanal der Einsatz-App (ADR 0007, ADR 0019). Der Server sendet nur Hinweise: «einsatz» (Einsatz neu laden)
/// und «meldung» (Alarm, Nachricht, Ende, Test). Die Daten holt die App über die API, wo die Rechte geprüft werden.
/// Mitgliedschaft prüft die Policy beim Verbinden; die App fragt zusätzlich regelmässig ab, falls die Verbindung fehlt.
/// </summary>
public sealed class EinsatzHub : Hub
{
    public const string Pfad = "/echtzeit";

    internal static string MandantGruppe(string kennung) => "m:" + kennung.ToLowerInvariant();

    internal static string KontoGruppe(string kennung, Guid kontoId) => $"k:{kennung.ToLowerInvariant()}:{kontoId}";

    public override async Task OnConnectedAsync()
    {
        var http = Context.GetHttpContext();
        var kennung = http?.GetRouteValue("mandant") as string;
        var konto = Context.User?.FindFirstValue("sub");
        if (kennung is null || !Guid.TryParse(konto, out var kontoId))
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, MandantGruppe(kennung));
        await Groups.AddToGroupAsync(Context.ConnectionId, KontoGruppe(kennung, kontoId));
        await base.OnConnectedAsync();
    }
}
