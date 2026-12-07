using System.Reflection;

namespace Swiftwater.Architecture.Tests;

/// <summary>Findet die Assemblies der Lösung und ordnet sie Schicht und Modul zu.</summary>
internal static class Loesung
{
    public const string Praefix = "Swiftwater.";

    private static readonly string[] Ausserhalb = ["SharedKernel", "Infrastructure", "Api"];

    private static readonly Lazy<IReadOnlyList<Assembly>> AlleAssemblies = new(Laden);

    public static IReadOnlyList<Assembly> Assemblies => AlleAssemblies.Value;

    public static IEnumerable<Assembly> Schicht(string schicht) =>
        Assemblies.Where(a => Name(a).EndsWith("." + schicht, StringComparison.Ordinal) && Modul(a) is not null);

    /// <summary>Name des Moduls («Plattform») oder null für SharedKernel, Infrastructure und Api.</summary>
    public static string? Modul(Assembly assembly)
    {
        var teile = Name(assembly).Split('.');
        return teile.Length == 3 && !Ausserhalb.Contains(teile[1]) ? teile[1] : null;
    }

    public static string Name(Assembly assembly) => assembly.GetName().Name!;

    private static List<Assembly> Laden()
    {
        var verzeichnis = AppContext.BaseDirectory;
        return Directory.GetFiles(verzeichnis, Praefix + "*.dll")
            .Where(pfad => !Path.GetFileName(pfad).Contains(".Tests", StringComparison.Ordinal))
            .Select(pfad => Assembly.LoadFrom(pfad))
            .ToList();
    }
}
