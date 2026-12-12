using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Contracts;

/// <summary>
/// Zugriff anderer Module (Lage) auf einen Einsatz: Sichtbarkeit, Leitung, Teilnahme und eingeschaltete Funktionen
/// nach den Regeln des Einsatz-Kerns, dazu Log und Benachrichtigung der offenen Apps.
/// </summary>
public interface IEinsatzZugriff
{
    /// <summary>Lädt den Einsatz für die handelnde Person; nicht sichtbare Einsätze gelten als nicht gefunden.</summary>
    Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct);

    /// <summary>
    /// Lädt den laufenden Einsatz zum Token der öffentlichen Ansicht (OE-02), ohne Person: Leitung und Teilnahme sind
    /// aus. Ungültige Links, ausgeschaltete Funktion «pub» und beendete Einsätze gelten als nicht gefunden.
    /// </summary>
    Task<Result<EinsatzZugriffDto>> OeffentlichAsync(string token, CancellationToken ct);

    /// <summary>Schreibt einen Eintrag ins Einsatzlog (Art und Daten wie im Einsatz-Kern).</summary>
    Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct);

    /// <summary>Alle offenen Apps des Mandanten laden den Einsatz neu.</summary>
    Task GeaendertAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Aktive Einsatzkräfte mit Leitung, Einrückoption, Spezialrolle und letztem Standort.</summary>
    Task<Result<IReadOnlyList<EinsatzkraftStandDto>>> EinsatzkraefteAsync(Guid akteur, Guid einsatzId, CancellationToken ct);

    /// <summary>Meldung an die genannten Personen; Push gemäss Stufe (Kritisch, Hoch, Normal, Leise, Keine).</summary>
    Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct);
}

/// <summary>Eine aktive Einsatzkraft mit letztem Standort.</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Leitung">Hat Rechte der Einsatzleitung.</param>
/// <param name="EinrueckoptionId">Gewählte Einrückoption.</param>
/// <param name="SpezialrolleId">Spezialrolle oder leer.</param>
/// <param name="StandortTeilen">Die Einrückoption teilt den Standort.</param>
/// <param name="Breite">Letzter Standort (WGS84) oder leer.</param>
/// <param name="Laenge">Letzter Standort.</param>
/// <param name="StandortZeit">Zeit des letzten Standorts.</param>
/// <param name="Manuell">Standort von Hand gesetzt.</param>
public sealed record EinsatzkraftStandDto(
    Guid KontoId,
    string Name,
    bool Leitung,
    Guid EinrueckoptionId,
    Guid? SpezialrolleId,
    bool StandortTeilen,
    double? Breite,
    double? Laenge,
    DateTimeOffset? StandortZeit,
    bool Manuell);

/// <summary>Wird aufgerufen, wenn eine Teilnahme endet (Austritt, Wechsel, Entfernen) oder der Einsatz beendet wird.</summary>
public interface ITeilnahmeBeendet
{
    /// <summary>Teilnahme beendet; <paramref name="kontoId"/> leer = ganzer Einsatz beendet.</summary>
    Task BeendetAsync(Guid einsatzId, Guid? kontoId, CancellationToken ct);
}

/// <summary>Ein Einsatz aus Sicht der handelnden Person.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Alarmzeit">Alarmeingang, Standard für den Zeitpunkt eines PLS (SG-03).</param>
/// <param name="Laeuft">Noch nicht beendet.</param>
/// <param name="Leitung">Die Person hat Rechte der Einsatzleitung (EI-10).</param>
/// <param name="Teilnehmend">Die Person nimmt aktiv teil.</param>
/// <param name="Funktionen">Beim Einsatztyp eingeschaltete Funktionen (FU-02).</param>
/// <param name="Rettlinge">Rettlinge des Einsatzes.</param>
public sealed record EinsatzZugriffDto(
    Guid Id,
    Guid EinsatztypId,
    DateTimeOffset Alarmzeit,
    bool Laeuft,
    bool Leitung,
    bool Teilnehmend,
    IReadOnlyList<string> Funktionen,
    IReadOnlyList<RettlingKurzDto> Rettlinge)
{
    public bool FunktionAn(string funktion) => Funktionen.Contains(funktion);
}

/// <summary>Rettling mit Stand (Vermisst, StandortBekannt, Gerettet).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Nummer">Fortlaufende Nummer.</param>
/// <param name="Stand">Vermisst, StandortBekannt oder Gerettet.</param>
public sealed record RettlingKurzDto(Guid Id, int Nummer, string Stand);

/// <summary>Erfährt, wenn jemand den Status «Im Wasser» setzt oder verlässt (ST-07); das Modul Sicherheit startet bzw. beendet die Wasserzeit.</summary>
public interface IStatusEmpfaenger
{
    Task WasserAsync(Guid einsatzId, Guid kontoId, bool imWasser, Guid akteur, CancellationToken ct);
}

/// <summary>Status einer Teilnahme aus anderen Modulen nachführen (ST-07: Wasserzeit gestartet oder beendet).</summary>
public interface ITeilnahmestatus
{
    Task WasserAsync(Guid einsatzId, Guid kontoId, bool imWasser, Guid? akteur, CancellationToken ct);
}

/// <summary>Empfängt die Standortmeldungen der Teilnehmenden (z. B. für die abgesuchten Strecken, SG-20).</summary>
public interface IStandortEmpfaenger
{
    Task StandortAsync(StandortMeldung meldung, CancellationToken ct);
}

/// <summary>Eine Standortmeldung im laufenden Einsatz.</summary>
/// <param name="EinsatzId">Einsatz der Teilnahme.</param>
/// <param name="KontoId">Meldende Person.</param>
/// <param name="Funktionen">Beim Einsatztyp eingeschaltete Funktionen.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Genauigkeit">Genauigkeit in Metern.</param>
/// <param name="Manuell">Von Hand gesetzt.</param>
/// <param name="Zeit">Zeitpunkt.</param>
/// <param name="AbstandGewaesser">Vom Gerät gemessener Abstand zum nächsten Gewässer in Metern, falls bekannt.</param>
/// <param name="Bewegung">Vom Gerät erkannte Bewegung: «fahrzeug», «schnell», «bewegt» (Bewegungssensor), «still» oder leer.</param>
public sealed record StandortMeldung(
    Guid EinsatzId,
    Guid KontoId,
    IReadOnlyList<string> Funktionen,
    double Breite,
    double Laenge,
    double? Genauigkeit,
    bool Manuell,
    DateTimeOffset Zeit,
    double? AbstandGewaesser = null,
    string? Bewegung = null);

/// <summary>Frühere Teilnahmen einer Person, z. B. für Checklisten nach dem Einsatzende (CL-06).</summary>
public interface ITeilnahmeVerlauf
{
    /// <summary>Einsätze, die seit <paramref name="seit"/> beendet wurden und an denen die Person teilgenommen hat.</summary>
    Task<IReadOnlyList<BeendeteTeilnahmeDto>> BeendeteAsync(Guid kontoId, DateTimeOffset seit, CancellationToken ct);
}

/// <summary>Teilnahme an einem beendeten Einsatz.</summary>
/// <param name="EinsatzId">Einsatz.</param>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Typname">Name des Einsatztyps.</param>
/// <param name="Meldung">Alarmmeldung.</param>
/// <param name="Beendet">Ende des Einsatzes.</param>
/// <param name="SpezialrolleId">Letzte Spezialrolle der Person oder leer.</param>
/// <param name="Funktionen">Beim Einsatztyp eingeschaltete Funktionen.</param>
public sealed record BeendeteTeilnahmeDto(Guid EinsatzId, Guid EinsatztypId, string Typname, string Meldung, DateTimeOffset Beendet, Guid? SpezialrolleId, IReadOnlyList<string> Funktionen);

/// <summary>Zugriff anderer Module auf die Verknüpfung eines gemeinsamen Einsatzes (ADR 0040), z. B. für die gemeinsame Konferenz.</summary>
public interface IVerbundZugriff
{
    /// <summary>Verbund des Einsatzes oder null.</summary>
    Task<VerbundZugriffDto?> VerbundAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Verbund zum Schlüssel, wenn der anfragende Partner daran beteiligt ist; sonst null.</summary>
    Task<VerbundZugriffDto?> FuerPartnerAsync(Guid schluessel, Guid partnerId, CancellationToken ct);
}

/// <summary>Verknüpfung eines gemeinsamen Einsatzes.</summary>
/// <param name="EinsatzId">Eigener Einsatz.</param>
/// <param name="Schluessel">Gemeinsamer Schlüssel aller Organisationen (nur zwischen Servern).</param>
/// <param name="Gastgeber">Die eigene Organisation hat ausgelöst.</param>
/// <param name="GastgeberPartnerId">Beim Mitglied die Vereinbarung mit dem Gastgeber.</param>
/// <param name="Partner">Beim Gastgeber die verknüpften, nicht beendeten Partner.</param>
/// <param name="Beendet">Der gemeinsame Einsatz ist beendet.</param>
public sealed record VerbundZugriffDto(Guid EinsatzId, Guid Schluessel, bool Gastgeber, Guid? GastgeberPartnerId, IReadOnlyList<Guid> Partner, bool Beendet);
