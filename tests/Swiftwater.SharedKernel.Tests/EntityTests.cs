namespace Swiftwater.SharedKernel.Tests;

public sealed class EntityTests
{
    private sealed class Testentitaet(int id) : Entity<int>(id);

    private sealed class AndereEntitaet(int id) : Entity<int>(id);

    [Fact]
    public void Gleich_bei_gleicher_Kennung_und_gleichem_Typ()
    {
        Assert.Equal(new Testentitaet(1), new Testentitaet(1));
        Assert.NotEqual(new Testentitaet(1), new Testentitaet(2));
    }

    [Fact]
    public void Ungleich_bei_anderem_Typ()
    {
        Assert.NotEqual<object>(new Testentitaet(1), new AndereEntitaet(1));
    }
}
