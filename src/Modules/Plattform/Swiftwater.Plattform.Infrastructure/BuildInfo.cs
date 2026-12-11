using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Swiftwater.Plattform.Application.Abstraktionen;

namespace Swiftwater.Plattform.Infrastructure;

/// <summary>Liest die Version aus der Assembly des Hosts und die Umgebung aus dem Host.</summary>
internal sealed class BuildInfo : IBuildInfo
{
    private readonly IHostEnvironment _umgebung;

    public BuildInfo(IHostEnvironment umgebung)
    {
        _umgebung = umgebung;
        var assembly = Assembly.GetEntryAssembly() ?? typeof(BuildInfo).Assembly;
        Build = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "0.0.0";

        // «1.2.3-test.4+abcdef» → «1.2.3»: Vorabkennung und Commit gehören nicht in die öffentliche Antwort (VS-04).
        Version = Build.Split('+', 2)[0].Split('-', 2)[0];
        Kennung = KennungBilden(assembly, Build);
    }

    public string Version { get; }

    public string Build { get; }

    public string Umgebung => _umgebung.EnvironmentName;

    public string Kennung { get; }

    /// <summary>
    /// Hash aus Build und Zeitpunkt der ausgelieferten Datei: wechselt mit jedem Deployment, bleibt bei einem
    /// Neustart gleich und lässt keinen Schluss auf den Commit zu (VS-11).
    /// </summary>
    private static string KennungBilden(Assembly assembly, string build)
    {
        var zeit = string.IsNullOrEmpty(assembly.Location)
            ? DateTime.UtcNow
            : File.GetLastWriteTimeUtc(assembly.Location);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(build + "|" + zeit.Ticks));
        return Convert.ToHexStringLower(hash.AsSpan(0, 8));
    }
}
