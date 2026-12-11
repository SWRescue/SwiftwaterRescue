using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Application;

/// <summary>Transkription einer Durchsage im Hintergrund (FK-08); der Mandant ist gesetzt.</summary>
public sealed class Transkribierer(
    IKommunikationSpeicher speicher,
    ITranskription transkription,
    IGeheimnisschutz schutz,
    IEinsatzZugriff einsaetze)
{
    public async Task AusfuehrenAsync(Guid durchsageId, CancellationToken ct)
    {
        var d = await speicher.DurchsageAsync(durchsageId, ct);
        if (d is null || d.TranskriptStand != Durchsage.TranskriptOffen)
        {
            return;
        }

        var e = await speicher.FunkeinstellungenAsync(ct);
        var a = await speicher.AufnahmeAsync(d.Id, ct);
        string? text = null;
        if (Funkregeln.Transkription(e, schutz) is { } zugang && a is not null)
        {
            text = await transkription.TranskribierenAsync(zugang, a.Daten, d.Format, ct);
        }

        d.Transkribiert(text);
        await speicher.SpeichernAsync(ct);
        await einsaetze.GeaendertAsync(d.EinsatzId, ct);
    }
}

/// <summary>
/// Teilnahme oder Einsatz beendet: Beim Einsatzende gilt die Aufbewahrung des Einsatztyps (FK-09), Links für
/// Externe verfallen (FK-10) und Stummschaltungen entfallen.
/// </summary>
internal sealed class FunkTeilnahmeEnde(IKommunikationSpeicher speicher, ISystemstart system, TimeProvider zeit) : ITeilnahmeBeendet
{
    public async Task BeendetAsync(Guid einsatzId, Guid? kontoId, CancellationToken ct)
    {
        if (kontoId is not null)
        {
            return;
        }

        var einsatz = await system.EinsatzAsync(einsatzId, ct);
        var typ = einsatz is null ? null : (await speicher.FunkTypenAsync(ct)).FirstOrDefault(t => t.EinsatztypId == einsatz.EinsatztypId);
        var aufbewahrung = typ?.Aufbewahrung ?? Aufbewahrung.Beides;
        var weg = new List<Guid>();
        foreach (var d in await speicher.DurchsagenAsync(einsatzId, ct))
        {
            if (d.Aufbewahren(aufbewahrung))
            {
                weg.Add(d.Id);
            }
        }

        foreach (var g in await speicher.GastlinksAsync(einsatzId, ct))
        {
            g.Entfernen(zeit.GetUtcNow());
        }

        foreach (var s in await speicher.StummAsync(einsatzId, ct))
        {
            speicher.Entfernen(s);
        }

        await speicher.SpeichernAsync(ct);
        if (weg.Count > 0)
        {
            await speicher.AufnahmenLoeschenAsync(weg, ct);
        }
    }
}

/// <summary>Konto gelöscht: gemeldete Geräte entfernen.</summary>
internal sealed class KommunikationPersonEntfernt(IKommunikationSpeicher speicher) : IPersonEntfernt
{
    public Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct) =>
        kontoGeloescht ? speicher.PersonLoeschenAsync(kontoId, ct) : Task.CompletedTask;
}

public static class KommunikationApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddKommunikationApplication(this IServiceCollection services)
    {
        Handler<FunkImEinsatz>(services);
        services.AddScoped<Foederation.Contracts.IPartnerroute, FunkKonferenzRoute>();
        Handler<FunkGast>(services);
        Handler<FunkVerwaltung>(services);
        Handler<MailalarmVerwaltung>(services);
        Handler<Erreichbarkeit>(services);
        Handler<Faelligkeiten>(services);
        services.AddScoped<Mailverarbeitung>();
        services.AddScoped<Transkribierer>();
        services.AddScoped<ITeilnahmeBeendet, FunkTeilnahmeEnde>();
        services.AddScoped<IPersonEntfernt, KommunikationPersonEntfernt>();
        return services;
    }

    private static void Handler<T>(IServiceCollection services)
        where T : class
    {
        services.AddScoped<T>();
        foreach (var schnittstelle in typeof(T).GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IHandler<,>)))
        {
            services.AddScoped(schnittstelle, sp => sp.GetRequiredService<T>());
        }
    }
}
