using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Push-Geräte der Konten (gemeinsame Datenbank, Schema «push»).</summary>
public interface IPushGeraeteSpeicher
{
    Task<PushGeraet?> NachTokenAsync(string token, CancellationToken ct);

    Task<IReadOnlyList<PushGeraet>> VonKontenAsync(IReadOnlyCollection<Guid> konten, CancellationToken ct);

    void Hinzufuegen(PushGeraet geraet);

    void Entfernen(PushGeraet geraet);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Öffentliche Konfiguration für Web-Push; ohne Firebase-Dienstkonto ist Push aus.</summary>
public interface IPushKonfiguration
{
    PushKonfigurationDto Oeffentlich();
}

public sealed record PushGeraetAnmeldenBefehl(Guid Akteur, Guid? SitzungId, PushGeraetAnfrage Daten);

public sealed record PushGeraetAbmeldenBefehl(Guid Akteur, string Token);

public sealed record PushKonfigurationAbfrage;

/// <summary>
/// Meldet ein Gerät für Push an (EI-03). Ein Token gehört immer nur einem Konto: Meldet sich am selben Gerät
/// eine andere Person an, wechselt es zu ihr, sonst erhielte die frühere Person weiter deren Alarme.
/// </summary>
public sealed class PushGeraetHandler(IPushGeraeteSpeicher speicher, TimeProvider zeit)
    : IHandler<PushGeraetAnmeldenBefehl, Erledigt>, IHandler<PushGeraetAbmeldenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(PushGeraetAnmeldenBefehl befehl, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var token = befehl.Daten.Token?.Trim() ?? "";
        if (await speicher.NachTokenAsync(token, ct) is { } vorhanden)
        {
            vorhanden.Uebernehmen(befehl.Akteur, befehl.SitzungId, jetzt);
        }
        else
        {
            var neu = PushGeraet.Anmelden(befehl.Akteur, befehl.SitzungId, token, befehl.Daten.Plattform, jetzt);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            speicher.Hinzufuegen(neu.Wert);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    /// <summary>Beim Abmelden oder Ausschalten; fremde Tokens bleiben unberührt.</summary>
    public async Task<Result<Erledigt>> Handle(PushGeraetAbmeldenBefehl befehl, CancellationToken ct)
    {
        if (await speicher.NachTokenAsync(befehl.Token?.Trim() ?? "", ct) is { } geraet && geraet.KontoId == befehl.Akteur)
        {
            speicher.Entfernen(geraet);
            await speicher.SpeichernAsync(ct);
        }

        return Erledigt.Wert;
    }
}

public sealed class PushKonfigurationAbfrageHandler(IPushKonfiguration konfiguration) : IHandler<PushKonfigurationAbfrage, PushKonfigurationDto>
{
    public Task<Result<PushKonfigurationDto>> Handle(PushKonfigurationAbfrage abfrage, CancellationToken ct) =>
        Task.FromResult<Result<PushKonfigurationDto>>(konfiguration.Oeffentlich());
}
