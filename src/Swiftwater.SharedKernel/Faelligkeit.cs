namespace Swiftwater.SharedKernel;

/// <summary>
/// Zeitgesteuerte Arbeit eines Moduls (z. B. Erinnerungen); läuft mit den Fälligkeiten des Mandanten
/// (offene Seiten jede Minute oder Cron-Adresse), der Mandant ist gesetzt.
/// </summary>
public interface IFaelligkeit
{
    Task AusfuehrenAsync(DateTimeOffset jetzt, CancellationToken ct);
}
