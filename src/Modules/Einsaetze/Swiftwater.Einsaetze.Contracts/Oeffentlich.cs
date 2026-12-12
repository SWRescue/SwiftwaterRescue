using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Öffentliche Ansicht ein- oder ausschalten (OE-01, OE-03).</summary>
/// <param name="Ein">Eingeschaltet; Ausschalten macht den Link ungültig.</param>
/// <param name="Anonym">Namen ausblenden: Spezialrolle bzw. Einrückoption statt Namen (Standard).</param>
/// <param name="Log">Einsatzlog zeigen.</param>
public sealed record OeffentlichAnfrage(bool Ein, bool Anonym = true, bool Log = true);

/// <summary>Stand der öffentlichen Ansicht für die Einsatzleitung bzw. die Verwaltung der Planungen.</summary>
/// <param name="Ein">Eingeschaltet.</param>
/// <param name="Anonym">Namen ausgeblendet.</param>
/// <param name="Log">Einsatzlog sichtbar.</param>
/// <param name="Token">Geheimer Teil des Links; nur eingeschaltet.</param>
public sealed record OeffentlichDto(bool Ein, bool Anonym, bool Log, string? Token);

/// <summary>Was die öffentliche Ansicht zeigt (OE-02, OE-05).</summary>
/// <param name="Zustand">«wartet» (vorbereitete Übung vor dem Start), «laeuft» oder «beendet».</param>
/// <param name="Titel">Titel der Planung (wartet).</param>
/// <param name="Typname">Einsatztyp.</param>
/// <param name="Typfarbe">Farbe des Einsatztyps.</param>
/// <param name="Meldung">Aufgebotsmeldung.</param>
/// <param name="Alarmzeit">Alarmeingang.</param>
/// <param name="Beendet">Ende des Einsatzes.</param>
/// <param name="Anonym">Namen ausgeblendet.</param>
/// <param name="Lage">Lage ohne Benutzer-IDs, Nachrichten und Aufgebot; nur während der Einsatz läuft.</param>
/// <param name="Log">Einsatzlog, neueste zuerst, höchstens 300 Einträge; nur wenn eingeschaltet.</param>
/// <param name="Geschwindigkeit">Einheit der Geschwindigkeiten nach Vorgabe der Organisation: ms, kmh oder beide (KO-09).</param>
public sealed record OeffentlicheAnsichtDto(
    string Zustand,
    string? Titel,
    string? Typname,
    string? Typfarbe,
    string? Meldung,
    DateTimeOffset? Alarmzeit,
    DateTimeOffset? Beendet,
    bool Anonym,
    EinsatzLageDto? Lage,
    IReadOnlyList<EinsatzlogDto>? Log,
    string Geschwindigkeit);

/// <summary>
/// Link der öffentlichen Ansicht für vorbereitete Planungen (OE-05): Das Modul Planungen prüft die Rechte; beim Start
/// gilt der Link für den neuen Einsatz.
/// </summary>
public interface IOeffentlicheAnsicht
{
    /// <summary>Stand des Links einer noch nicht gestarteten Planung.</summary>
    Task<OeffentlichDto> PlanungAsync(Guid planungId, CancellationToken ct);

    /// <summary>Link einer Planung ein- oder ausschalten bzw. umstellen.</summary>
    Task<Result<OeffentlichDto>> PlanungSetzenAsync(Guid planungId, string titel, OeffentlichAnfrage anfrage, CancellationToken ct);

    /// <summary>Link einer gelöschten Planung entfernen.</summary>
    Task PlanungEntfernenAsync(Guid planungId, CancellationToken ct);
}
