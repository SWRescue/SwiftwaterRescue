namespace Swiftwater.SharedKernel;

/// <summary>Basis jeder Entität: Gleichheit über die Kennung.</summary>
public abstract class Entity<TId>
    where TId : notnull
{
    protected Entity(TId id) => Id = id;

    // protected init: EF Core setzt die Kennung beim Laden, der Code nur im Konstruktor
    public TId Id { get; protected init; }

    public override bool Equals(object? obj) =>
        obj is Entity<TId> andere && andere.GetType() == GetType() && EqualityComparer<TId>.Default.Equals(Id, andere.Id);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
