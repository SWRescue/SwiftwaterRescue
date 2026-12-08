using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Datenschutz;

/// <summary>
/// Sichert einen Einsatz vor dem Anonymisieren (LO-23): alle Zeilen aller Module mit der Kennung des Einsatzes und die
/// davon abhängigen Zeilen, dazu die Konten der Organisation (Namen), Dateien und Standorte als GeoJSON.
/// </summary>
internal sealed class Einsatzsicherer(IOrganisationSpeicher speicher, IEnumerable<IDatenexport> module, IApplikationslog log, TimeProvider zeit)
    : IEinsatzsicherung
{
    public Task<bool> VorhandenAsync(Guid einsatzId, CancellationToken ct) => speicher.EinsatzsicherungVorhandenAsync(einsatzId, ct);

    public async Task<Result> SichernAsync(Guid einsatzId, CancellationToken ct)
    {
        try
        {
            var jetzt = zeit.GetUtcNow();
            var (tabellen, dateien) = await DatenschutzHandler.SammelnAsync(module, new Exportumfang(null, Dateien: true, Einsatz: einsatzId), ct);
            var uebersicht = new
            {
                art = "einsatzsicherung",
                einsatz = einsatzId,
                erstellt = jetzt,
                hinweis = "Sicherung vor dem Anonymisieren. Je Tabelle JSON und CSV (Strichpunkt, UTF-8). Ohne Passwörter, Schlüssel und Zugangstoken.",
                tabellen = tabellen.Select(t => new { modul = t.Modul, name = t.Name, eintraege = t.Zeilen.Count }),
                dateien = dateien.Count,
            };
            speicher.Hinzufuegen(Einsatzsicherung.Neu(einsatzId, Exportpaket.Zip(tabellen, dateien, uebersicht, standorte: true), jetzt));
            await speicher.SpeichernAsync(ct);
            await log.SchreibenAsync(Logstufe.Info, "anonymisierung", "Einsatz vor dem Anonymisieren gesichert", null, ct);
            return Result.Erfolg();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await log.SchreibenAsync(Logstufe.Fehler, "anonymisierung", $"Sicherung vor dem Anonymisieren fehlgeschlagen: {ex.GetType().Name}", null, ct);
            return Fehler.Konflikt("anonymisierung.sicherung", "Die Sicherung des Einsatzes ist fehlgeschlagen; es wurde nicht anonymisiert.");
        }
    }
}
