using NetArchTest.Rules;

namespace Swiftwater.Architecture.Tests;

/// <summary>Clean Architecture: Abhängigkeiten zeigen nach innen (Konzept #315, Abschnitt 3).</summary>
public sealed class SchichtenTests
{
    private static readonly string[] Technik =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Microsoft.Data.SqlClient",
        "Npgsql",
        "Azure",
    ];

    [Fact]
    public void Module_sind_vorhanden()
    {
        Assert.NotEmpty(Loesung.Schicht("Domain"));
        Assert.NotEmpty(Loesung.Schicht("Application"));
    }

    [Fact]
    public void Domain_kennt_weder_Application_noch_Infrastructure_noch_Technik()
    {
        foreach (var assembly in Loesung.Schicht("Domain"))
        {
            var ergebnis = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny([.. Technik, .. VerboteneSchichten(assembly, "Application", "Infrastructure", "Contracts")])
                .GetResult();

            Assert.True(ergebnis.IsSuccessful, Meldung(assembly.GetName().Name, ergebnis));
        }
    }

    [Fact]
    public void Application_kennt_weder_Infrastructure_noch_Technik()
    {
        foreach (var assembly in Loesung.Schicht("Application"))
        {
            var ergebnis = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny([.. Technik, .. VerboteneSchichten(assembly, "Infrastructure"), "Swiftwater.Api"])
                .GetResult();

            Assert.True(ergebnis.IsSuccessful, Meldung(assembly.GetName().Name, ergebnis));
        }
    }

    [Fact]
    public void Contracts_haengen_nur_vom_SharedKernel_ab()
    {
        foreach (var assembly in Loesung.Schicht("Contracts"))
        {
            var fremde = assembly.GetReferencedAssemblies()
                .Select(r => r.Name!)
                .Where(n => n.StartsWith(Loesung.Praefix, StringComparison.Ordinal) && n != "Swiftwater.SharedKernel")
                .ToList();

            Assert.True(fremde.Count == 0, $"{assembly.GetName().Name} referenziert {string.Join(", ", fremde)}");
        }
    }

    [Fact]
    public void SharedKernel_haengt_von_keinem_anderen_Projekt_ab()
    {
        var kernel = Loesung.Assemblies.Single(a => Loesung.Name(a) == "Swiftwater.SharedKernel");
        var fremde = kernel.GetReferencedAssemblies().Where(r => r.Name!.StartsWith(Loesung.Praefix, StringComparison.Ordinal));

        Assert.Empty(fremde);
    }

    private static IEnumerable<string> VerboteneSchichten(System.Reflection.Assembly assembly, params string[] schichten) =>
        schichten.Select(s => $"Swiftwater.{Loesung.Modul(assembly)}.{s}");

    internal static string Meldung(string? assembly, NetArchTest.Rules.TestResult ergebnis) =>
        $"{assembly}: {string.Join(", ", ergebnis.FailingTypeNames ?? [])}";
}
