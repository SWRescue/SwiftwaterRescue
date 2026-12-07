using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Application.Organisation;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Infrastructure;

/// <summary>Ein Konto aus der Konfiguration (<c>Identitaet:StartKonten</c>).</summary>
public sealed class StartKonto
{
    public string Anmeldename { get; set; } = string.Empty;

    public string? Name { get; set; }

    public string? Email { get; set; }

    public string Passwort { get; set; } = string.Empty;

    /// <summary>Darf Organisationen anlegen und verwalten.</summary>
    public bool PlattformAdministrator { get; set; }

    /// <summary>Kennungen der Organisationen, in denen das Konto Systemadministrator wird.</summary>
    public IList<string> Systemadministrator { get; } = [];

    /// <summary>Beim ersten Anmelden ein eigenes Passwort verlangen (Standard).</summary>
    public bool PasswortWechselNoetig { get; set; } = true;
}

/// <summary>
/// Legt beim Start die Konten aus <c>Identitaet:StartKonten</c> an, wenn es sie noch nicht gibt: die erste
/// Plattform-Administration einer neuen Installation und Konten zum lokalen Entwickeln. Bestehende Konten
/// bleiben unverändert; fehlende Rollen Systemadministrator werden ergänzt. Läuft nach den Start-Mandanten.
/// </summary>
internal sealed partial class StartKonten(
    IServiceProvider dienste,
    IConfiguration konfiguration,
    ILogger<StartKonten> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var konten = konfiguration.GetSection("Identitaet:StartKonten").Get<List<StartKonto>>() ?? [];
        foreach (var eintrag in konten.Where(k => !string.IsNullOrWhiteSpace(k.Anmeldename)))
        {
            if (!await KontoAsync(eintrag, cancellationToken))
            {
                continue;
            }

            foreach (var kennung in eintrag.Systemadministrator)
            {
                await SystemadministratorAsync(eintrag, kennung, cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task<bool> KontoAsync(StartKonto eintrag, CancellationToken ct)
    {
        using var scope = dienste.CreateScope();
        var katalog = scope.ServiceProvider.GetRequiredService<IKatalogSpeicher>();
        if (await katalog.KontoNachAnmeldenameOderEmailAsync(eintrag.Anmeldename, ct) is not null)
        {
            return true;
        }

        var anlage = scope.ServiceProvider.GetRequiredService<KontoAnlage>();
        var neu = await anlage.AnlegenAsync(
            eintrag.Anmeldename, eintrag.Name ?? eintrag.Anmeldename, eintrag.Email, eintrag.Passwort,
            Passwortregeln.Standard, ct, eintrag.PasswortWechselNoetig);
        if (!neu.IstErfolg)
        {
            LogFehler(logger, eintrag.Anmeldename, neu.Fehler.Beschreibung);
            return false;
        }

        neu.Wert.PlattformAdministratorSetzen(eintrag.PlattformAdministrator);
        await katalog.SpeichernAsync(ct);
        LogAngelegt(logger, neu.Wert.Anmeldename);
        return true;
    }

    private async Task SystemadministratorAsync(StartKonto eintrag, string kennung, CancellationToken ct)
    {
        using var scope = dienste.CreateScope();
        var mandant = await scope.ServiceProvider.GetRequiredService<IMandantKatalog>().NachKennungAsync(kennung, ct);
        if (mandant is null)
        {
            LogFehler(logger, eintrag.Anmeldename, $"Organisation «{kennung}» gibt es nicht.");
            return;
        }

        scope.ServiceProvider.GetRequiredService<IMandantKontextSetzen>().Setzen(mandant.Id, mandant.Verbindungsname);
        var einsetzen = scope.ServiceProvider.GetRequiredService<IHandler<SystemadministratorEinsetzenBefehl, MitgliedDto>>();
        var ergebnis = await einsetzen.Handle(
            new SystemadministratorEinsetzenBefehl(new SystemadministratorAnfrage(eintrag.Anmeldename, null, null, null)), ct);
        if (!ergebnis.IstErfolg)
        {
            LogFehler(logger, eintrag.Anmeldename, ergebnis.Fehler.Beschreibung);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Start-Konto {Anmeldename} angelegt")]
    private static partial void LogAngelegt(ILogger logger, string anmeldename);

    [LoggerMessage(Level = LogLevel.Error, Message = "Start-Konto {Anmeldename}: {Grund}")]
    private static partial void LogFehler(ILogger logger, string anmeldename, string grund);
}
