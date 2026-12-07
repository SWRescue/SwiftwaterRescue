using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Swiftwater.Organisation.Domain.Applog;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.Organisation.Infrastructure.Persistenz.Applog;
using Swiftwater.Organisation.Infrastructure.Persistenz.Organisation;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Infrastructure;

/// <summary>
/// Schreibt das Applikationslog des Mandanten (VW-06) und löscht dabei höchstens stündlich je Mandant die
/// Einträge nach Ablauf der Frist (VW-07). Fehler beim Schreiben brechen den Anwendungsfall nicht ab.
/// </summary>
internal sealed partial class Applikationslog(
    IMandantKontext mandant,
    IServiceProvider dienste,
    TimeProvider zeit,
    ILogger<Applikationslog> logger) : IApplikationslog
{
    private static readonly ConcurrentDictionary<MandantId, DateTimeOffset> LetzteBereinigung = new();

    public async Task SchreibenAsync(Logstufe stufe, string bereich, string text, Guid? kontoId, CancellationToken ct)
    {
        LogEintrag(logger, stufe, bereich, text);
        if (!mandant.IstGesetzt)
        {
            return;
        }

        try
        {
            var jetzt = zeit.GetUtcNow();
            var db = dienste.GetRequiredService<ApplogDbContext>();
            db.Eintraege.Add(new Logeintrag(jetzt, stufe, bereich, text, kontoId));
            await db.SaveChangesAsync(ct);

            var letzte = LetzteBereinigung.GetValueOrDefault(mandant.MandantId);
            if (jetzt - letzte > TimeSpan.FromHours(1))
            {
                LetzteBereinigung[mandant.MandantId] = jetzt;
                var org = dienste.GetRequiredService<OrganisationDbContext>();
                var frist = await org.Einstellungen.AsNoTracking().Select(e => (int?)e.ApplogFristTage).FirstOrDefaultAsync(ct)
                    ?? Organisationseinstellungen.ApplogFristStandard;
                var grenze = jetzt.AddDays(-frist);
                await db.Eintraege.Where(e => e.Zeit < grenze).ExecuteDeleteAsync(ct);
            }
        }
        catch (Exception fehler) when (fehler is DbUpdateException or InvalidOperationException or Microsoft.Data.SqlClient.SqlException)
        {
            LogFehlgeschlagen(logger, fehler);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applog {Stufe} {Bereich}: {Text}")]
    private static partial void LogEintrag(ILogger logger, Logstufe stufe, string bereich, string text);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Applog konnte nicht geschrieben werden")]
    private static partial void LogFehlgeschlagen(ILogger logger, Exception fehler);
}
