using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Contracts;

/// <summary>Eintrag des Katalogs, wie ihn die Auflösung des Mandanten einer Anfrage braucht.</summary>
public sealed record MandantEintrag(MandantId Id, string Kennung, string Name, bool Aktiv, string Verbindungsname);

/// <summary>
/// Liest den Katalog der Mandanten. Für die Auflösung je Anfrage; Ergebnisse dürfen kurz
/// zwischengespeichert sein (Sperren wirkt deshalb mit bis zu einer Minute Verzögerung).
/// </summary>
public interface IMandantKatalog
{
    Task<MandantEintrag?> NachKennungAsync(string kennung, CancellationToken ct);

    Task<MandantEintrag?> NachIdAsync(MandantId id, CancellationToken ct);

    /// <summary>Alle aktiven Mandanten, ohne Zwischenspeicher; für Hintergrunddienste, die je Mandant arbeiten.</summary>
    Task<IReadOnlyList<MandantEintrag>> AktiveAsync(CancellationToken ct);

    /// <summary>Vergisst zwischengespeicherte Einträge eines Mandanten, z. B. nach dem Sperren.</summary>
    void Vergessen(MandantEintrag eintrag);
}
