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

    /// <summary>Schreibt einen Eintrag ins Einsatzlog (Art und Daten wie im Einsatz-Kern).</summary>
    Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct);

    /// <summary>Alle offenen Apps des Mandanten laden den Einsatz neu.</summary>
    Task GeaendertAsync(Guid einsatzId, CancellationToken ct);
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
public sealed record StandortMeldung(
    Guid EinsatzId,
    Guid KontoId,
    IReadOnlyList<string> Funktionen,
    double Breite,
    double Laenge,
    double? Genauigkeit,
    bool Manuell,
    DateTimeOffset Zeit);
