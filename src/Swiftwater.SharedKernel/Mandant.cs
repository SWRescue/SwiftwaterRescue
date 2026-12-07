namespace Swiftwater.SharedKernel;

/// <summary>Kennung eines Mandanten (einer Organisation auf der Plattform), ADR 0004.</summary>
public readonly record struct MandantId(Guid Wert)
{
    public static MandantId Neu() => new(Guid.CreateVersion7());

    public override string ToString() => Wert.ToString();
}

/// <summary>
/// Entität, die einem Mandanten gehört. Jede solche Tabelle hat die Spalte <c>TenantId</c>;
/// EF Core filtert darauf global (ADR 0004). Ein Architekturtest prüft, dass jede Entität
/// entweder diese Schnittstelle umsetzt oder mit <see cref="MandantenuebergreifendAttribute"/> markiert ist.
/// </summary>
public interface IMandantGebunden
{
    MandantId TenantId { get; }
}

/// <summary>Markiert eine Entität, die ausdrücklich keinem Mandanten gehört (z. B. Katalog, Konto).</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MandantenuebergreifendAttribute : Attribute
{
    public MandantenuebergreifendAttribute(string begruendung) => Begruendung = begruendung;

    /// <summary>Warum die Entität keinem Mandanten gehört; Pflicht, damit Ausnahmen begründet sind.</summary>
    public string Begruendung { get; }
}
