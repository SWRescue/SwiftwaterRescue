namespace Swiftwater.Plattform.Application.Abstraktionen;

/// <summary>Angaben zum Build und zur Umgebung; umgesetzt in Infrastructure.</summary>
public interface IBuildInfo
{
    /// <summary>Release-Version MAJOR.MINOR.PATCH (VS-01), ohne Vorabkennung und Commit.</summary>
    string Version { get; }

    /// <summary>Volle Kennung des Builds, z. B. «0.1.0+12.abc1234» (Abstand zum Release und Commit, VS-03).</summary>
    string Build { get; }

    string Umgebung { get; }

    /// <summary>
    /// Kennung der Auslieferung (VS-06, VS-11): je Deployment verschieden, über Neustarts gleich, und nicht der Commit.
    /// </summary>
    string Kennung { get; }
}
