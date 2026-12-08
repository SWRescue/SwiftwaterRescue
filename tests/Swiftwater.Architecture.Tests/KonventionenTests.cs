using NetArchTest.Rules;
using Swiftwater.SharedKernel;

namespace Swiftwater.Architecture.Tests;

public sealed class KonventionenTests
{
    [Fact]
    public void Handler_sind_sealed()
    {
        foreach (var assembly in Loesung.Schicht("Application"))
        {
            var ergebnis = Types.InAssembly(assembly)
                .That().ImplementInterface(typeof(IHandler<,>))
                .Should().BeSealed()
                .GetResult();

            Assert.True(ergebnis.IsSuccessful, SchichtenTests.Meldung(assembly.GetName().Name, ergebnis));
        }
    }

    /// <summary>ADR 0004: Jede Entität gehört einem Mandanten oder ist ausdrücklich mandantenübergreifend.</summary>
    [Fact]
    public void Entitaeten_sind_mandantengebunden_oder_ausdruecklich_uebergreifend()
    {
        var ohneMandant = Loesung.Schicht("Domain")
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } && IstEntitaet(t))
            .Where(t => !typeof(IMandantGebunden).IsAssignableFrom(t))
            .Where(t => !t.IsDefined(typeof(MandantenuebergreifendAttribute), inherit: false))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(ohneMandant.Count == 0, "Ohne TenantId: " + string.Join(", ", ohneMandant));
    }

    /// <summary>Das OpenAPI-Schema benennt Typen ohne Namensraum; gleiche Namen in zwei Modulen überschreiben sich.</summary>
    [Fact]
    public void Vertragstypen_haben_eindeutige_Namen()
    {
        var doppelt = Loesung.Schicht("Contracts")
            .SelectMany(a => a.GetExportedTypes())
            .Where(t => !t.IsNested)
            .GroupBy(t => t.Name)
            .Where(g => g.Count() > 1)
            .Select(g => string.Join(" / ", g.Select(t => t.FullName)))
            .ToList();

        Assert.True(doppelt.Count == 0, "Gleiche Namen: " + string.Join("; ", doppelt));
    }

    private static bool IstEntitaet(Type typ)
    {
        for (var basis = typ.BaseType; basis is not null; basis = basis.BaseType)
        {
            if (basis.IsGenericType && basis.GetGenericTypeDefinition() == typeof(Entity<>))
            {
                return true;
            }
        }

        return false;
    }
}
