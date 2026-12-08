namespace Swiftwater.Umwelt.Contracts;

/// <summary>Wassertemperatur aus den Messstationen des BAFU für andere Module (Wasserzeit, WZT-04, WZT-11).</summary>
public interface IWassertemperatur
{
    /// <summary>
    /// Nächste Station mit aktueller Wassertemperatur im Umkreis eines der Punkte; null, wenn keine im Umkreis liegt.
    /// Ohne erreichbare Messwerte ebenfalls null mit <see cref="WassertemperaturErgebnis.Erreichbar"/> = false.
    /// </summary>
    Task<WassertemperaturErgebnis> NaechsteAsync(IReadOnlyList<(double Breite, double Laenge)> punkte, double umkreisKm, CancellationToken ct);
}

/// <summary>Ergebnis der Suche nach der Wassertemperatur.</summary>
/// <param name="Erreichbar">Messwerte des BAFU waren abrufbar.</param>
/// <param name="Grad">Temperatur in °C oder leer.</param>
/// <param name="Station">Gewässer und Name der Station mit Distanz, z. B. «Aare, Brugg (1.2 km)».</param>
/// <param name="Messzeit">Zeit der Messung.</param>
public sealed record WassertemperaturErgebnis(bool Erreichbar, double? Grad, string? Station, DateTimeOffset? Messzeit);
