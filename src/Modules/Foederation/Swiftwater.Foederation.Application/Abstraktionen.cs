using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Foederation.Domain;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Application;

/// <summary>Speicher des Moduls Foederation im Mandanten der Anfrage.</summary>
public interface IFoederationSpeicher
{
    Task<IReadOnlyList<Partner>> PartnerAsync(CancellationToken ct);

    Task<Partner?> PartnerAsync(Guid id, CancellationToken ct);

    /// <summary>Externer Partner mit dieser Schlüsselkennung.</summary>
    Task<Partner?> NachKidAsync(string kid, CancellationToken ct);

    /// <summary>Interner Partner mit dieser Kennung (Mandant derselben Plattform).</summary>
    Task<Partner?> NachInternerKennungAsync(string kennung, CancellationToken ct);

    void Hinzufuegen(Partner partner);

    void Entfernen(Partner partner);

    /// <summary>Merkt sich den Einmalwert; false, wenn er schon verwendet wurde (PO-13). Löscht abgelaufene Werte.</summary>
    Task<bool> EinmalwertMerkenAsync(string kid, string wert, DateTimeOffset jetzt, CancellationToken ct);

    /// <summary>Einstellungen der Föderation; legt sie beim ersten Aufruf an (noch nicht gespeichert).</summary>
    Task<Foederationseinstellung> EinstellungAsync(CancellationToken ct);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Sendet eine Anfrage an einen Partner: intern im Prozess, extern über HTTP mit Signatur (ADR 0006).</summary>
public interface IPartnerKanal
{
    Task<Partnerantwort> SendenAsync(Partner partner, string route, JsonNode? daten, CancellationToken ct);
}

/// <summary>Angaben zu dieser Instanz.</summary>
public interface IEigeneInstanz
{
    /// <summary>Basisadresse, unter der Partner diese Instanz erreichen (Konfiguration), oder leer.</summary>
    string Adresse { get; }

    /// <summary>Version der Software.</summary>
    string Version { get; }
}

public static class FoederationApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddFoederationApplication(this IServiceCollection services)
    {
        Handler<FoederationVerwaltung>(services);
        services.AddScoped<FoederationEmpfang>();
        services.AddScoped<IPartnerroute, Begruessung>();
        services.AddScoped<IPartnerverzeichnis, Partnerverzeichnis>();
        services.AddScoped<IDatenquellen, FoederationDatenquellen>();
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

/// <summary>Partner für andere Module.</summary>
internal sealed class Partnerverzeichnis(IFoederationSpeicher speicher, IPartnerKanal kanal, IMandantKatalog katalog, IMandantKontext mandant) : IPartnerverzeichnis
{
    public async Task<string> EigenerNameAsync(CancellationToken ct) => (await katalog.NachIdAsync(mandant.MandantId, ct))?.Name ?? string.Empty;

    public async Task<IReadOnlyList<PartnerKurz>> PartnerAsync(CancellationToken ct) =>
        (await speicher.PartnerAsync(ct)).Select(p => new PartnerKurz(p.Id, p.Name, p.Bereit)).ToList();

    public async Task<Partnerantwort> SendenAsync(Guid partnerId, string route, JsonNode? daten, CancellationToken ct)
    {
        var p = await speicher.PartnerAsync(partnerId, ct);
        if (p is null)
        {
            return Partnerantwort.Fehler("foederation.partner_unbekannt");
        }

        return p.Bereit ? await kanal.SendenAsync(p, route, daten, ct) : Partnerantwort.Fehler("foederation.nicht_bereit");
    }
}

/// <summary>Empfänger auf der Seite «Rechtliches» (PO-12): die aktiven Partner mit Host.</summary>
internal sealed class FoederationDatenquellen(IFoederationSpeicher speicher) : IDatenquellen
{
    public async Task<IReadOnlyList<Datenquelle>> QuellenAsync(CancellationToken ct)
    {
        var liste = new List<Datenquelle>();
        foreach (var p in (await speicher.PartnerAsync(ct)).Where(p => p.Bereit).OrderBy(p => p.Name, StringComparer.CurrentCulture))
        {
            var ziel = p.Art == Partnerart.Extern && Uri.TryCreate(p.Adresse, UriKind.Absolute, out var u)
                ? (Text: $"Empfänger {u.Host}", Link: $"{u.Scheme}://{u.Host}")
                : (Text: "Empfänger: Organisation auf derselben Plattform", Link: (string?)null);
            liste.Add(new("foederation", $"Partnerorganisation {p.Name}", $"{ziel.Text}. Lage, Rettlinge und Nachrichten gemeinsamer Einsätze.", ziel.Link, null));
        }

        return liste;
    }
}
