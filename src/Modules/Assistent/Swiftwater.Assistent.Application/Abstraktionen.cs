using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Assistent.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Assistent.Application;

/// <summary>Speicher des Moduls Assistent im Mandanten der Anfrage.</summary>
public interface IAssistentSpeicher
{
    /// <summary>Einstellungen des Mandanten, beim ersten Zugriff mit Standardwerten angelegt (erst mit Speichern dauerhaft).</summary>
    Task<Assistenteinstellungen> EinstellungenAsync(CancellationToken ct);

    /// <summary>Eigene Wahl; mit <paramref name="erstellen"/> wird ein fehlender Eintrag angelegt.</summary>
    Task<Assistentwahl?> WahlAsync(Guid kontoId, bool erstellen, CancellationToken ct);

    void Hinzufuegen(Assistentnutzung nutzung);

    /// <summary>Anfragen seit dem Zeitpunkt, insgesamt oder einer Person.</summary>
    Task<int> AnzahlAsync(DateTimeOffset seit, Guid? kontoId, CancellationToken ct);

    Task<IReadOnlyList<Assistentnutzung>> NutzungenAsync(DateTimeOffset seit, CancellationToken ct);

    Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Zugang zum Sprachmodell (AI-01).</summary>
/// <param name="Anbieter">«openai» oder «anthropic».</param>
/// <param name="Url">Basis-URL ohne abschliessenden Schrägstrich.</param>
/// <param name="Modell">Modell.</param>
/// <param name="Schluessel">Schlüssel im Klartext, leer ohne.</param>
/// <param name="WartezeitS">Wartezeit in Sekunden.</param>
/// <param name="MaxTokens">Höchste Antwortlänge.</param>
public sealed record Sprachzugang(string Anbieter, string Url, string Modell, string? Schluessel, int WartezeitS, int MaxTokens);

/// <summary>Eine Nachricht an das Modell.</summary>
/// <param name="Rolle">«user» oder «assistant».</param>
/// <param name="Text">Text.</param>
public sealed record Sprachnachricht(string Rolle, string Text);

/// <summary>Antwort des Modells; bei Fehlern ein stabiler Code ohne Inhalt.</summary>
public sealed record Sprachantwort(bool Ok, string Text, string? Fehlercode, int Eingabe, int Ausgabe)
{
    public static Sprachantwort Fehler(string code) => new(false, string.Empty, code, 0, 0);
}

/// <summary>Ruft das Sprachmodell über die OpenAI-kompatible Schnittstelle oder die Messages-API von Anthropic auf.</summary>
public interface ISprachmodell
{
    Task<Sprachantwort> FragenAsync(Sprachzugang zugang, string system, IReadOnlyList<Sprachnachricht> nachrichten, CancellationToken ct);
}

public static class AssistentApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddAssistentApplication(this IServiceCollection services)
    {
        Handler<AssistentVerwaltung>(services);
        Handler<AssistentFragen>(services);
        services.AddScoped<IDatenquellen, AssistentDatenquellen>();
        services.AddScoped<IPersonEntfernt, AssistentPersonEntfernt>();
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

/// <summary>Empfänger der Daten auf der Seite «Rechtliches» (AI-07): nur solange der Assistent eingeschaltet ist.</summary>
internal sealed class AssistentDatenquellen(IAssistentSpeicher speicher) : IDatenquellen
{
    public async Task<IReadOnlyList<Datenquelle>> QuellenAsync(CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        if (!e.Bereit || !Uri.TryCreate(e.Url, UriKind.Absolute, out var u))
        {
            return [];
        }

        var schutz = "Namen werden je Einsatztyp durch Bezeichnungen ersetzt, Koordinaten gerundet; Antworten gelten erst nach Übernahme.";
        return [new("ai", $"AI-Assistent ({e.Modell})", $"Empfänger {u.Host}. {schutz}", $"{u.Scheme}://{u.Host}", null)];
    }
}

/// <summary>Entfernt die eigene Wahl und die Nutzung einer gelöschten Person.</summary>
internal sealed class AssistentPersonEntfernt(IAssistentSpeicher speicher) : IPersonEntfernt
{
    public Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct) => speicher.PersonLoeschenAsync(kontoId, ct);
}
