namespace Swiftwater.SharedKernel;

/// <summary>Daten, Dienst oder Anbieter, an den die App Anfragen richtet (RC-03, RC-04).</summary>
/// <param name="Bereich">karte, geodaten, helikopter oder hydro.</param>
/// <param name="Name">Bezeichnung bzw. Server.</param>
/// <param name="Quellenangabe">Quellenangabe bzw. Urheber.</param>
/// <param name="Link">Website oder Nutzungsbedingungen.</param>
/// <param name="Lizenz">Lizenz.</param>
public sealed record Datenquelle(string Bereich, string Name, string? Quellenangabe, string? Link, string? Lizenz);

/// <summary>
/// Liefert die Datenquellen eines Moduls gemäss den aktuellen Einstellungen des Mandanten der Anfrage, für die Seite
/// «Impressum, Lizenzen &amp; Datenschutz». Ausgeschaltete Quellen fehlen.
/// </summary>
public interface IDatenquellen
{
    Task<IReadOnlyList<Datenquelle>> QuellenAsync(CancellationToken ct);
}
