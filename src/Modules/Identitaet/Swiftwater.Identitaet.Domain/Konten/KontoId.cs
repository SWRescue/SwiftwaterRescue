namespace Swiftwater.Identitaet.Domain.Konten;

/// <summary>Kennung eines Kontos; ein Konto gilt für alle Organisationen einer Person (ADR 0005).</summary>
public readonly record struct KontoId(Guid Wert)
{
    public static KontoId Neu() => new(Guid.CreateVersion7());

    public override string ToString() => Wert.ToString();
}
