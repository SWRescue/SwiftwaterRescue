using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Swiftwater.Assistent.Domain;

/// <summary>Welcher Modus für eine Person gilt (AI-04).</summary>
public static class Freigaberegeln
{
    public const string Verwaltung = "adm";

    /// <summary>Freie Fragen gibt es nur «Auf Abruf» (AI-08).</summary>
    public const string Frage = "chat";

    /// <summary>
    /// Höchster Modus über die Benutzerrollen und die Spezialrolle im Einsatz (nur ausserhalb der Verwaltung).
    /// Ohne gespeicherte Freigaben erhält die Systemadministration überall «Auf Abruf».
    /// </summary>
    public static Modus Modus(
        IReadOnlyList<Freigabe> freigaben,
        IReadOnlyCollection<Guid> benutzerrollen,
        bool systemadministration,
        Guid? spezialrolle,
        string funktion,
        string bereich)
    {
        Modus m;
        if (freigaben.Count == 0)
        {
            m = systemadministration ? Domain.Modus.AufAbruf : Domain.Modus.Aus;
        }
        else
        {
            var rollen = benutzerrollen.Select(r => "u:" + r).ToHashSet(StringComparer.Ordinal);
            if (spezialrolle is { } s && bereich != Verwaltung)
            {
                rollen.Add("r:" + s);
            }

            m = freigaben
                .Where(f => f.Funktion == funktion && f.Bereich == bereich && rollen.Contains(f.Rolle))
                .Select(f => f.Modus)
                .DefaultIfEmpty(Domain.Modus.Aus)
                .Max();
        }

        return funktion == Frage && m > Domain.Modus.AufAbruf ? Domain.Modus.AufAbruf : m;
    }

    /// <summary>Höchster Modus einer Funktion über alle Bereiche, ohne Spezialrolle (für das Profil).</summary>
    public static Modus Hoechst(
        IReadOnlyList<Freigabe> freigaben, IReadOnlyCollection<Guid> benutzerrollen, bool systemadministration, IEnumerable<string> bereiche, string funktion) =>
        bereiche.Select(b => Modus(freigaben, benutzerrollen, systemadministration, null, funktion, b)).DefaultIfEmpty(Domain.Modus.Aus).Max();

    /// <summary>Die eigene Wahl kann den Modus nur senken.</summary>
    public static Modus MitWahl(Modus freigegeben, IReadOnlyDictionary<string, Modus> wahl, string funktion) =>
        wahl.TryGetValue(funktion, out var w) && w < freigegeben ? w : freigegeben;
}

/// <summary>
/// Ersetzt Namen vor dem Senden durch Bezeichnungen («Person 1») und in der Antwort zurück; rundet Koordinaten (AI-05).
/// Freitexte können Namen enthalten, die nicht in der Liste stehen.
/// </summary>
public sealed class Datenschutzfilter
{
    private static readonly string[] Koordinatenfelder = ["breite", "laenge", "lat", "lon", "lng"];
    private readonly Dictionary<string, string> _bezeichnung = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _name = new(StringComparer.OrdinalIgnoreCase);
    private readonly Regex? _hin;
    private readonly Regex? _zurueck;

    public Datenschutzfilter(IEnumerable<string> namen, bool ersetzen)
    {
        if (!ersetzen)
        {
            return;
        }

        var liste = namen.Select(n => n.Trim()).Where(n => n.Length >= 2).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(n => n.Length).ToList();
        for (var i = 0; i < liste.Count; i++)
        {
            _bezeichnung[liste[i]] = $"Person {i + 1}";
            _name[$"Person {i + 1}"] = liste[i];
        }

        if (liste.Count > 0)
        {
            // Ein Durchgang mit allen Namen (längste zuerst): Ersetztes wird nicht nochmals ersetzt.
            _hin = Wort(string.Join('|', liste.Select(Regex.Escape)));
            _zurueck = Wort(string.Join('|', _name.Keys.OrderByDescending(k => k.Length).ThenByDescending(k => k, StringComparer.Ordinal).Select(Regex.Escape)));
        }
    }

    /// <summary>Es wurden Namen ersetzt.</summary>
    public bool Aktiv => _hin is not null;

    public string Ersetzen(string text) => _hin is null ? text : _hin.Replace(text, m => _bezeichnung[m.Value]);

    /// <summary>Ersetzt Namen in allen Textwerten; Schlüssel bleiben unverändert.</summary>
    public void Ersetzen(JsonNode? knoten)
    {
        if (_hin is null)
        {
            return;
        }

        switch (knoten)
        {
            case JsonObject o:
                foreach (var (schluessel, wert) in o.ToList())
                {
                    if (wert is JsonValue v && v.TryGetValue<string>(out var s))
                    {
                        o[schluessel] = Ersetzen(s);
                    }
                    else
                    {
                        Ersetzen(wert);
                    }
                }

                break;
            case JsonArray a:
                for (var i = 0; i < a.Count; i++)
                {
                    if (a[i] is JsonValue v && v.TryGetValue<string>(out var s))
                    {
                        a[i] = Ersetzen(s);
                    }
                    else
                    {
                        Ersetzen(a[i]);
                    }
                }

                break;
        }
    }

    /// <summary>Bezeichnungen in der Antwort wieder durch Namen ersetzen.</summary>
    public string Zurueck(string text) => _zurueck is null ? text : _zurueck.Replace(text, m => _name[m.Value]);

    /// <summary>Rundet Koordinaten auf drei Nachkommastellen (etwa 100 m).</summary>
    public static void Runden(JsonNode? knoten)
    {
        switch (knoten)
        {
            case JsonObject o:
                foreach (var (schluessel, wert) in o.ToList())
                {
                    if (wert is JsonValue v && Koordinatenfelder.Contains(schluessel, StringComparer.OrdinalIgnoreCase) && v.TryGetValue<double>(out var d))
                    {
                        o[schluessel] = Math.Round(d, 3);
                    }
                    else
                    {
                        Runden(wert);
                    }
                }

                break;
            case JsonArray a:
                foreach (var e in a)
                {
                    Runden(e);
                }

                break;
        }
    }

    private static Regex Wort(string muster) =>
        new($"(?<![\\p{{L}}\\p{{N}}])(?:{muster})(?![\\p{{L}}\\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}
