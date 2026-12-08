using System.Text;
using Swiftwater.Organisation.Application.Abstraktionen;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace Swiftwater.Organisation.Infrastructure;

/// <summary>
/// Einfaches PDF über PdfPig mit eingebetteter Schrift Liberation Sans (SIL OFL 1.1, wegen der Umlaute):
/// Titel, Kopfzeilen und Abschnitte, Zeilen werden umbrochen, Seiten nummeriert. Zeichen ausserhalb von
/// Latin-1 und Latin Extended-A werden ersetzt.
/// </summary>
internal sealed class AuszugPdf : IAuszugPdf
{
    private const double Rand = 50;
    private const double Groesse = 9;
    private const double Zeilenabstand = 12;

    /// <summary>Zeichen je Zeile bei 9 pt auf A4 (Liberation Sans, vorsichtig geschätzt).</summary>
    private const int ZeichenJeZeile = 100;

    private static readonly Lazy<byte[]> Schrift = new(() =>
    {
        using var s = typeof(AuszugPdf).Assembly.GetManifestResourceStream("Schriften.LiberationSans-Regular.ttf")
            ?? throw new InvalidOperationException("Schrift Liberation Sans fehlt.");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    });

    public byte[] Erstellen(PdfInhalt inhalt)
    {
        var builder = new PdfDocumentBuilder();
        var normal = builder.AddTrueTypeFont(Schrift.Value);
        var seiten = new List<PdfPageBuilder>();
        PdfPageBuilder seite = null!;
        double y = 0;

        void NeueSeite()
        {
            seite = builder.AddPage(PageSize.A4);
            seiten.Add(seite);
            y = seite.PageSize.Height - Rand;
        }

        void Zeile(string text, PdfDocumentBuilder.AddedFont schrift, double groesse, double abstand)
        {
            if (y < Rand + abstand)
            {
                NeueSeite();
            }

            seite.AddText(Bereinigen(text), groesse, new PdfPoint(Rand, y), schrift);
            y -= abstand;
        }

        NeueSeite();
        Zeile(inhalt.Titel, normal, 16, 24);
        foreach (var k in inhalt.Kopf)
        {
            foreach (var teil in Umbrechen(k))
            {
                Zeile(teil, normal, 10, 14);
            }
        }

        foreach (var a in inhalt.Abschnitte)
        {
            y -= 8;
            Zeile(a.Titel, normal, 11, 16);
            foreach (var z in a.Zeilen)
            {
                if (z is null)
                {
                    y -= Zeilenabstand / 2;
                    continue;
                }

                foreach (var teil in Umbrechen(z))
                {
                    Zeile(teil, normal, Groesse, Zeilenabstand);
                }
            }
        }

        for (var i = 0; i < seiten.Count; i++)
        {
            seiten[i].AddText($"{i + 1} / {seiten.Count}", 8, new PdfPoint(seiten[i].PageSize.Width - Rand - 30, Rand / 2), normal);
        }

        return builder.Build();
    }

    /// <summary>Bricht an Leerzeichen um, zu lange Wörter hart.</summary>
    internal static IEnumerable<string> Umbrechen(string text)
    {
        foreach (var absatz in text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            var rest = absatz;
            while (rest.Length > ZeichenJeZeile)
            {
                var schnitt = rest.LastIndexOf(' ', ZeichenJeZeile);
                if (schnitt <= 0)
                {
                    schnitt = ZeichenJeZeile;
                }

                yield return rest[..schnitt];
                rest = rest[schnitt..].TrimStart();
            }

            yield return rest;
        }
    }

    /// <summary>Nur druckbare Zeichen aus Latin-1 und Latin Extended-A; andere fehlen der Schrift womöglich.</summary>
    internal static string Bereinigen(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            sb.Append(c switch
            {
                '…' => "...",
                '–' or '—' => "-",
                '«' or '»' => c.ToString(),
                '‘' or '’' => "'",
                '“' or '”' or '„' => "\"",
                '\t' => " ",
                _ when c is >= ' ' and <= '~' or >= '\u00A0' and <= '\u017F' => c.ToString(),
                _ => "?",
            });
        }

        return sb.ToString();
    }
}
