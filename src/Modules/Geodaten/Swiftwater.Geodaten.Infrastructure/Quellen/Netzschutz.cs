using System.Net;
using System.Net.Sockets;

namespace Swiftwater.Geodaten.Infrastructure.Quellen;

/// <summary>
/// Verbindungen zu einstellbaren Adressen (Overpass-Server) nur ins öffentliche Internet: Die Adresse wird beim Verbinden aufgelöst
/// und geprüft, damit niemand über die Einstellung interne Dienste erreicht (auch nicht über wechselnde DNS-Antworten).
/// </summary>
internal static class Netzschutz
{
    public static SocketsHttpHandler Handler(bool interneErlaubt) => new()
    {
        AllowAutoRedirect = false,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        ConnectCallback = async (kontext, ct) =>
        {
            var adressen = await Dns.GetHostAddressesAsync(kontext.DnsEndPoint.Host, ct);
            var ziel = adressen.FirstOrDefault(a => interneErlaubt || Oeffentlich(a))
                ?? throw new HttpRequestException("Adresse im internen Netz nicht erlaubt");
            var socket = new Socket(ziel.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(ziel, kontext.DnsEndPoint.Port), ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        },
    };

    public static bool Oeffentlich(IPAddress a)
    {
        if (a.IsIPv4MappedToIPv6)
        {
            a = a.MapToIPv4();
        }

        if (IPAddress.IsLoopback(a) || a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any) || a.IsIPv6LinkLocal || a.IsIPv6SiteLocal || a.IsIPv6Multicast)
        {
            return false;
        }

        var b = a.GetAddressBytes();
        if (a.AddressFamily == AddressFamily.InterNetwork)
        {
            return !(b[0] == 10 || b[0] == 0 || b[0] == 127 || (b[0] == 169 && b[1] == 254) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) || b[0] >= 224);
        }

        return (b[0] & 0xFE) != 0xFC; // fc00::/7 (Unique Local)
    }
}
