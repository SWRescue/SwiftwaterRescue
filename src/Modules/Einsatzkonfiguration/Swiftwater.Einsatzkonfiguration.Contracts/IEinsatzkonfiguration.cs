namespace Swiftwater.Einsatzkonfiguration.Contracts;

/// <summary>Einsatzkonfiguration des laufenden Mandanten für andere Module (ab Etappe 4: Einsatz starten, Funktionen prüfen).</summary>
public interface IEinsatzkonfiguration
{
    /// <summary>Einsatztyp, auch deaktivierte und gelöschte (bisherige Einsätze), oder null.</summary>
    Task<EinsatztypDto?> EinsatztypAsync(Guid id, CancellationToken ct);

    /// <summary>FU-02: Ist die Funktion beim Einsatztyp eingeschaltet? Unbekannte Typen und Funktionen: nein.</summary>
    Task<bool> FunktionAnAsync(Guid einsatztypId, string funktion, CancellationToken ct);

    /// <summary>Darf das Konto Einsätze dieses Typs starten (aktiv, nicht gelöscht, Startrolle oder Systemadministration)?</summary>
    Task<bool> DarfStartenAsync(Guid kontoId, Guid einsatztypId, CancellationToken ct);
}
