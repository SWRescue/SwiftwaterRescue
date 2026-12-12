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

    /// <summary>Ganze Konfiguration (aktive und deaktivierte Einträge, ohne gelöschte Typen); legt beim ersten Zugriff die Startwerte an.</summary>
    Task<EinsatzkonfigurationDto> KonfigurationAsync(CancellationToken ct);

    /// <summary>Vorlage für Externe oder null.</summary>
    Task<VorlageExterneDto?> VorlageAsync(Guid id, CancellationToken ct);

    /// <summary>Alle Vorlagen für Externe (aktive und deaktivierte).</summary>
    Task<IReadOnlyList<VorlageExterneDto>> VorlagenAsync(CancellationToken ct);

    /// <summary>Statusmeldungen und Eintreffzeit (ST-01 bis ST-09).</summary>
    Task<StatusvorgabenDto> StatusAsync(CancellationToken ct);
}
