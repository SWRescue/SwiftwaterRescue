using System.Globalization;
using System.Text;

namespace Swiftwater.Migration;

/// <summary>Eine PHP-Datenbank mit der Kennung und dem Namen der Organisation, die daraus entsteht.</summary>
public sealed record Quelle(string Kennung, string Name, PhpDaten Daten);

/// <summary>Ein Konto in einer Quelle.</summary>
public readonly record struct KontoSchluessel(string Kennung, int Id);

/// <summary>Vorschlag: zwei Konten verschiedener Organisationen gehören derselben Person.</summary>
public sealed record Kontopaar(KontoSchluessel A, KontoSchluessel B, string Grund, bool Bestaetigt);

/// <summary>
/// Liste zur Bestätigung (ADR 0018): Das Werkzeug schlägt Paare nach gleichem Anmeldenamen oder Namen vor,
/// die Plattform-Administration bestätigt sie in der Datei mit «ja». Nur bestätigte Paare werden zu einem Konto.
/// </summary>
public static class Zuordnung
{
    private const char Trenner = ';';

    private static readonly string[] Kopf =
        ["bestaetigt", "grund", "org_a", "id_a", "anmeldename_a", "name_a", "org_b", "id_b", "anmeldename_b", "name_b"];

    public static IReadOnlyList<Kontopaar> Vorschlagen(IReadOnlyList<Quelle> quellen)
    {
        ArgumentNullException.ThrowIfNull(quellen);
        var paare = new List<Kontopaar>();
        for (var i = 0; i < quellen.Count; i++)
        {
            for (var j = i + 1; j < quellen.Count; j++)
            {
                foreach (var a in quellen[i].Daten.Konten)
                {
                    foreach (var b in quellen[j].Daten.Konten)
                    {
                        var grund = Grund(a, b);
                        if (grund is not null)
                        {
                            paare.Add(new Kontopaar(new(quellen[i].Kennung, a.Id), new(quellen[j].Kennung, b.Id), grund, Bestaetigt: false));
                        }
                    }
                }
            }
        }

        return paare;
    }

    private static string? Grund(PhpKonto a, PhpKonto b)
    {
        var anmeldename = Gleich(a.Anmeldename, b.Anmeldename);
        var name = !string.IsNullOrWhiteSpace(a.Name) && Gleich(a.Name, b.Name);
        return (anmeldename, name) switch
        {
            (true, true) => "anmeldename+name",
            (true, false) => "anmeldename",
            (false, true) => "name",
            _ => null,
        };
    }

    private static bool Gleich(string? a, string? b) =>
        a is not null && b is not null && string.Equals(Normal(a), Normal(b), StringComparison.Ordinal);

    private static string Normal(string wert) =>
        string.Join(' ', wert.Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public static void Schreiben(string pfad, IReadOnlyList<Kontopaar> paare, IReadOnlyList<Quelle> quellen)
    {
        ArgumentNullException.ThrowIfNull(paare);
        var konten = quellen.SelectMany(q => q.Daten.Konten.Select(k => (Schluessel: new KontoSchluessel(q.Kennung, k.Id), k)))
            .ToDictionary(x => x.Schluessel, x => x.k);
        var text = new StringBuilder();
        text.AppendLine(string.Join(Trenner, Kopf));
        foreach (var p in paare)
        {
            var a = konten[p.A];
            var b = konten[p.B];
            text.AppendLine(string.Join(Trenner, [
                p.Bestaetigt ? "ja" : "", p.Grund,
                p.A.Kennung, p.A.Id.ToString(CultureInfo.InvariantCulture), Feld(a.Anmeldename), Feld(a.Name),
                p.B.Kennung, p.B.Id.ToString(CultureInfo.InvariantCulture), Feld(b.Anmeldename), Feld(b.Name),
            ]));
        }

        File.WriteAllText(pfad, text.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    /// <summary>Liest die bestätigte Liste; Zeilen ohne «ja» in der ersten Spalte zählen nicht.</summary>
    public static IReadOnlyList<Kontopaar> Lesen(string pfad)
    {
        var paare = new List<Kontopaar>();
        foreach (var (zeile, nummer) in File.ReadAllLines(pfad, Encoding.UTF8).Select((z, i) => (z, i + 1)).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(zeile))
            {
                continue;
            }

            var f = zeile.Split(Trenner);
            if (f.Length < Kopf.Length
                || !int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var idA)
                || !int.TryParse(f[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out var idB))
            {
                throw new FormatException($"Zeile {nummer} der Zuordnung ist ungültig.");
            }

            var ja = f[0].Trim().ToUpperInvariant() is "JA" or "J" or "X" or "YES";
            paare.Add(new Kontopaar(new(f[2].Trim(), idA), new(f[6].Trim(), idB), f[1].Trim(), ja));
        }

        return paare;
    }

    /// <summary>Fasst bestätigte Paare zu Personen zusammen (auch über mehr als zwei Organisationen).</summary>
    public static Dictionary<KontoSchluessel, KontoSchluessel> Personen(IEnumerable<Kontopaar> paare)
    {
        var eltern = new Dictionary<KontoSchluessel, KontoSchluessel>();
        KontoSchluessel Wurzel(KontoSchluessel k)
        {
            while (eltern.TryGetValue(k, out var e) && e != k)
            {
                k = e;
            }

            return k;
        }

        foreach (var p in paare.Where(p => p.Bestaetigt))
        {
            eltern.TryAdd(p.A, p.A);
            eltern.TryAdd(p.B, p.B);
            var a = Wurzel(p.A);
            var b = Wurzel(p.B);
            if (a != b)
            {
                eltern[b] = a;
            }
        }

        return eltern.Keys.ToDictionary(k => k, Wurzel);
    }

    // Trenner und Zeilenumbrüche in Namen würden die Spalten verschieben.
    private static string Feld(string? wert) => (wert ?? string.Empty).Replace(Trenner, ',').Replace('\n', ' ').Replace('\r', ' ');
}
