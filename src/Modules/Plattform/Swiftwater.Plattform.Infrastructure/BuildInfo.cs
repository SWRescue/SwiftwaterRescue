using System.Reflection;
using Microsoft.Extensions.Hosting;
using Swiftwater.Plattform.Application.Abstraktionen;

namespace Swiftwater.Plattform.Infrastructure;

/// <summary>Liest die Version aus der Assembly des Hosts und die Umgebung aus dem Host.</summary>
internal sealed class BuildInfo(IHostEnvironment umgebung) : IBuildInfo
{
    public string Version { get; } = LeseVersion();

    public string Umgebung => umgebung.EnvironmentName;

    private static string LeseVersion()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(BuildInfo).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "0.0.0";

        // «1.2.3+abcdef» → «1.2.3»: Die Commit-Kennung gehört nicht in die öffentliche Antwort.
        return version.Split('+', 2)[0];
    }
}
