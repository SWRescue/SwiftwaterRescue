using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Konzepte.Contracts;
using Swiftwater.Konzepte.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Konzepte.Application;

/// <summary>Einsatzkonzepte, Ladungen und Verhalten je Typ (Datenbank des Mandanten, Schema «konzepte»).</summary>
public interface IKonzepteSpeicher
{
    Task<IReadOnlyList<Konzept>> KonzepteAsync(CancellationToken ct);

    Task<IReadOnlyList<Konzeptladung>> LadungenAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Alle Ladungen (Statistik in der Verwaltung).</summary>
    Task<IReadOnlyList<Konzeptladung>> AlleLadungenAsync(CancellationToken ct);

    Task<IReadOnlyList<Typverhalten>> TypverhaltenAsync(CancellationToken ct);

    /// <summary>
    /// Speichert und meldet false, wenn eine andere Anfrage gleichzeitig dieselbe Ladung angelegt oder geändert hat;
    /// die betroffenen Einträge sind dann neu geladen bzw. verworfen.
    /// </summary>
    Task<bool> VersuchenAsync(CancellationToken ct);

    void Hinzufuegen<T>(T eintrag)
        where T : class;

    void Entfernen<T>(T eintrag)
        where T : class;

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Person aus der Organisation entfernt: aus den Zuteilungen der Posten nehmen.</summary>
internal sealed class KonzeptePersonEntfernt(IKonzepteSpeicher speicher) : IPersonEntfernt
{
    public async Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct)
    {
        foreach (var k in (await speicher.KonzepteAsync(ct)).Where(k => k.Elemente.Any(e => e.Personen.Contains(kontoId))))
        {
            k.PersonEntfernen(kontoId);
        }

        await speicher.SpeichernAsync(ct);
    }
}

/// <summary>Abbildung zwischen Domäne und Contracts.</summary>
internal static class Konzeptabbildung
{
    private static readonly (Konzeptelementart Art, string Name)[] Arten =
    [
        (Konzeptelementart.Posten, "posten"),
        (Konzeptelementart.Markierung, "markierung"),
        (Konzeptelementart.Bereich, "bereich"),
        (Konzeptelementart.Linie, "linie"),
        (Konzeptelementart.Extern, "extern"),
        (Konzeptelementart.Nachricht, "nachricht"),
        (Konzeptelementart.Nachbieten, "nachbieten"),
    ];

    private static readonly (Konzeptverhalten Verhalten, string Name)[] Verhalten =
    [
        (Konzeptverhalten.Aus, "aus"),
        (Konzeptverhalten.Hand, "hand"),
        (Konzeptverhalten.Vorschlagen, "vorschlagen"),
        (Konzeptverhalten.Automatisch, "automatisch"),
    ];

    public static string Art(Konzeptelementart art) => Array.Find(Arten, a => a.Art == art).Name;

    public static string Name(Konzeptverhalten v) => Array.Find(Verhalten, a => a.Verhalten == v).Name;

    public static Konzeptverhalten? VerhaltenLesen(string? name) =>
        Array.FindIndex(Verhalten, a => a.Name == name) is var i and >= 0 ? Verhalten[i].Verhalten : null;

    public static string Zustand(Ladezustand z) => z switch
    {
        Ladezustand.Vorschlag => "vorschlag",
        Ladezustand.Verworfen => "verworfen",
        Ladezustand.Geladen => "geladen",
        _ => "entfernt",
    };

    public static KonzeptelementDto Element(Konzeptelement e) =>
        new(e.Id, Art(e.Art), e.Vorausgewaehlt, e.Name, e.Farbe, e.Symbol, e.Punkte, e.Text, e.SpezialrolleId, e.RolleSetzen, e.Personen, e.Gruppen, e.Fahrzeug, e.Kuerzel, e.VorlageId);

    public static KonzeptAnfrage Daten(Konzept k) =>
        new(
            k.Name,
            k.Beschreibung,
            k.Geltung == Geltung.Bereich ? "bereich" : "gewaesser",
            k.Bereich,
            k.Linien,
            k.A,
            k.B,
            k.Puffer,
            k.Km,
            k.Verhalten is { } v ? Name(v) : null,
            k.Einsatztypen,
            [.. k.Elemente.Select(Element)]);

    /// <summary>Anfrage lesen: Geltung, Verhalten und Arten müssen bekannt sein.</summary>
    public static Result<KonzeptDaten> Lesen(KonzeptAnfrage d)
    {
        ArgumentNullException.ThrowIfNull(d);
        Geltung? geltung = d.Geltung switch
        {
            "bereich" => Geltung.Bereich,
            "gewaesser" => Geltung.Gewaesser,
            _ => null,
        };
        if (geltung is null)
        {
            return Fehler.Validierung("konzepte.geltung", "Unbekannter Geltungsbereich.");
        }

        var verhalten = VerhaltenLesen(d.Verhalten);
        if (d.Verhalten is not null && verhalten is null)
        {
            return Fehler.Validierung("konzepte.verhalten", "Unbekanntes Verhalten.");
        }

        var elemente = new List<Konzeptelement>();
        foreach (var e in d.Elemente ?? [])
        {
            var i = Array.FindIndex(Arten, a => a.Name == e.Art);
            if (i < 0)
            {
                return Fehler.Validierung("konzepte.element_art", "Unbekannte Art eines Elements.");
            }

            elemente.Add(new Konzeptelement(
                e.Id,
                Arten[i].Art,
                e.Vorausgewaehlt,
                e.Name,
                e.Farbe,
                e.Symbol,
                e.Punkte ?? [],
                e.Text,
                e.SpezialrolleId,
                e.RolleSetzen,
                e.Personen ?? [],
                e.Gruppen ?? [],
                e.Fahrzeug,
                e.Kuerzel,
                e.VorlageId));
        }

        return new KonzeptDaten(
            d.Name,
            d.Beschreibung,
            geltung.Value,
            d.Bereich ?? [],
            d.Linien ?? [],
            d.A,
            d.B,
            d.Puffer,
            d.Km,
            verhalten,
            d.Einsatztypen ?? [],
            elemente);
    }
}

public static class KonzepteApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddKonzepteApplication(this IServiceCollection services)
    {
        Handler<KonzepteVerwaltung>(services);
        Handler<KonzepteImEinsatz>(services);
        services.AddScoped<IPersonEntfernt, KonzeptePersonEntfernt>();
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
