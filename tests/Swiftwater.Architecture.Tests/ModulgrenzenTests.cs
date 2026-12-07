namespace Swiftwater.Architecture.Tests;

/// <summary>Module sprechen nur über die Contracts anderer Module miteinander (ADR 0002).</summary>
public sealed class ModulgrenzenTests
{
    [Fact]
    public void Module_verwenden_andere_Module_nur_ueber_Contracts()
    {
        var verstoesse = new List<string>();

        foreach (var assembly in Loesung.Assemblies.Where(a => Loesung.Modul(a) is not null))
        {
            var eigenesModul = Loesung.Modul(assembly);
            foreach (var referenz in assembly.GetReferencedAssemblies())
            {
                var teile = referenz.Name!.Split('.');
                var istFremdesModul = teile.Length == 3 && teile[0] == "Swiftwater"
                    && teile[1] is not ("SharedKernel" or "Infrastructure" or "Api")
                    && teile[1] != eigenesModul;

                if (istFremdesModul && teile[2] != "Contracts")
                {
                    verstoesse.Add($"{assembly.GetName().Name} → {referenz.Name}");
                }
            }
        }

        Assert.True(verstoesse.Count == 0, string.Join(Environment.NewLine, verstoesse));
    }
}
