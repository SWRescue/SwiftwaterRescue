using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Swiftwater.Einsatzkonfiguration.Infrastructure;
using Swiftwater.Identitaet.Infrastructure;
using Swiftwater.Infrastructure;
using Swiftwater.Organisation.Infrastructure;
using Swiftwater.Plattform.Infrastructure;

namespace Swiftwater.Migration;

/// <summary>
/// Übernahme aus dem PHP-System (ADR 0018). Ablauf:
///   1. swr-migration pruefen --quelle kennung=Name=pfad.sqlite [...] --zuordnung zuordnung.csv
///   2. zuordnung.csv prüfen, zusammengehörige Konten in der ersten Spalte mit «ja» bestätigen
///   3. swr-migration importieren --quelle ... --zuordnung zuordnung.csv [--bericht bericht.md]
///      Verbindung über ConnectionStrings__System (Umgebungsvariable), nie auf der Befehlszeile.
/// Testdaten: swr-migration beispiel --ziel a.sqlite --variante 0
/// </summary>
internal static class Werkzeug
{
    public static async Task<int> Main(string[] args)
    {
        var befehl = args.FirstOrDefault();

        var optionen = Optionen(args.Skip(1).ToArray());
        try
        {
            switch (befehl)
            {
                case "beispiel":
                    Beispieldaten.Schreiben(Pflicht(optionen, "ziel"), int.Parse(Einzeln(optionen, "variante") ?? "0", System.Globalization.CultureInfo.InvariantCulture), DateTimeOffset.UtcNow);
                    Console.WriteLine($"Beispieldatenbank geschrieben (Passwort aller Konten: {Beispieldaten.Passwort}).");
                    return 0;

                case "pruefen":
                    {
                        var quellen = Quellen(optionen);
                        var paare = Zuordnung.Vorschlagen(quellen);
                        var datei = Einzeln(optionen, "zuordnung") ?? "zuordnung.csv";
                        Zuordnung.Schreiben(datei, paare, quellen);
                        foreach (var q in quellen)
                        {
                            Console.WriteLine($"{q.Kennung}: {q.Daten.Konten.Count} Konten, {q.Daten.Gruppen.Count} Gruppen, {q.Daten.Einsatztypen.Count} Einsatztypen");
                        }

                        Console.WriteLine($"{paare.Count} mögliche Paare in «{datei}». Zusammengehörige mit «ja» bestätigen, dann importieren.");
                        return 0;
                    }

                case "importieren":
                    {
                        var quellen = Quellen(optionen);
                        var paare = Einzeln(optionen, "zuordnung") is { } datei ? Zuordnung.Lesen(datei) : [];
                        var builder = Host.CreateApplicationBuilder();
                        builder.Configuration.AddEnvironmentVariables();
                        builder.Services.AddSwiftwaterInfrastruktur(builder.Configuration);
                        builder.Services.AddPlattformModul();
                        builder.Services.AddIdentitaetModul();
                        builder.Services.AddOrganisationModul();
                        builder.Services.AddEinsatzkonfigurationModul(builder.Configuration);
                        using var host = builder.Build();
                        await host.StartAsync(); // wendet die Migrationen an
                        var bericht = await new Importeur(host.Services, TimeProvider.System).ImportierenAsync(quellen, paare, CancellationToken.None);
                        await host.StopAsync();
                        var text = bericht.AlsMarkdown("Bericht der Übernahme");
                        File.WriteAllText(Einzeln(optionen, "bericht") ?? "bericht.md", text);
                        Console.WriteLine(text);
                        return bericht.HatFehler ? 2 : 0;
                    }

                default:
                    Console.WriteLine("Befehle: beispiel --ziel <pfad> [--variante 0|1] | pruefen --quelle kennung=Name=pfad ... [--zuordnung datei]"
                        + " | importieren --quelle ... [--zuordnung datei] [--bericht datei]");
                    return 1;
            }
        }
        catch (Exception fehler) when (fehler is IOException or FormatException or ArgumentException or InvalidOperationException)
        {
            Console.Error.WriteLine(fehler.Message);
            return 1;
        }
    }

    private static Dictionary<string, List<string>> Optionen(string[] args)
    {
        var ergebnis = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Unerwartet: «{args[i]}».");
            }

            var name = args[i][2..];
            if (!ergebnis.TryGetValue(name, out var liste))
            {
                ergebnis[name] = liste = [];
            }

            liste.Add(args[i + 1]);
        }

        return ergebnis;
    }

    private static string? Einzeln(Dictionary<string, List<string>> optionen, string name) =>
        optionen.TryGetValue(name, out var liste) ? liste[^1] : null;

    private static string Pflicht(Dictionary<string, List<string>> optionen, string name) =>
        Einzeln(optionen, name) ?? throw new ArgumentException($"--{name} fehlt.");

    private static List<Quelle> Quellen(Dictionary<string, List<string>> optionen)
    {
        if (!optionen.TryGetValue("quelle", out var liste))
        {
            throw new ArgumentException("Mindestens eine --quelle kennung=Name=pfad angeben.");
        }

        return liste.Select(q =>
        {
            var teile = q.Split('=', 3);
            return teile.Length == 3
                ? new Quelle(teile[0].Trim(), teile[1].Trim(), PhpDaten.Lesen(teile[2]))
                : throw new ArgumentException($"«{q}»: Format kennung=Name=pfad.");
        }).ToList();
    }
}
