namespace Swiftwater.SharedKernel;

/// <summary>
/// Handler eines Anwendungsfalls (Vertical Slice). Befehle und Abfragen sind Records im selben
/// Ordner wie ihr Handler. Querschnitt (Rechte, Validierung, Protokoll) kommt später als
/// Dekorator dazu, ohne die Handler zu ändern.
/// </summary>
public interface IHandler<in TAnfrage, TAntwort>
    where TAnfrage : notnull
{
    Task<Result<TAntwort>> Handle(TAnfrage anfrage, CancellationToken ct);
}
