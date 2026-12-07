namespace Swiftwater.Plattform.Application.Abstraktionen;

/// <summary>Angaben zum Build und zur Umgebung; umgesetzt in Infrastructure.</summary>
public interface IBuildInfo
{
    string Version { get; }

    string Umgebung { get; }
}
