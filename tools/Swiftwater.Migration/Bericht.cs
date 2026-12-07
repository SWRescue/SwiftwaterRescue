using System.Globalization;
using System.Text;

namespace Swiftwater.Migration;

/// <summary>Ergebnis eines Laufs: Anzahlen je Organisation und Hinweise, was nicht oder anders übernommen wurde.</summary>
public sealed class Bericht
{
    private readonly SortedDictionary<string, SortedDictionary<string, int>> _anzahlen = new(StringComparer.Ordinal);
    private readonly List<string> _hinweise = [];

    public IReadOnlyList<string> Hinweise => _hinweise;

    public bool HatFehler { get; private set; }

    public void Zaehlen(string bereich, string was, int anzahl = 1)
    {
        if (!_anzahlen.TryGetValue(bereich, out var liste))
        {
            _anzahlen[bereich] = liste = new SortedDictionary<string, int>(StringComparer.Ordinal);
        }

        liste[was] = liste.GetValueOrDefault(was) + anzahl;
    }

    public int Anzahl(string bereich, string was) =>
        _anzahlen.TryGetValue(bereich, out var liste) ? liste.GetValueOrDefault(was) : 0;

    public void Hinweis(string bereich, string text) => _hinweise.Add($"[{bereich}] {text}");

    public void Fehler(string bereich, string text)
    {
        HatFehler = true;
        _hinweise.Add($"[{bereich}] FEHLER: {text}");
    }

    public string AlsMarkdown(string titel)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"# {titel}").AppendLine();
        foreach (var (bereich, liste) in _anzahlen)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"## {bereich}").AppendLine();
            text.AppendLine("| Was | Anzahl |").AppendLine("|---|---:|");
            foreach (var (was, anzahl) in liste)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"| {was} | {anzahl} |");
            }

            text.AppendLine();
        }

        text.AppendLine("## Hinweise").AppendLine();
        if (_hinweise.Count == 0)
        {
            text.AppendLine("Keine.");
        }

        foreach (var hinweis in _hinweise)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"- {hinweis}");
        }

        return text.ToString();
    }
}
