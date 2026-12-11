using System.Text;
using Swiftwater.SharedKernel.Druck;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace Swiftwater.Infrastructure.Dokumente;

/// <summary>Eingebettete Schrift Liberation Sans (SIL OFL 1.1) für PDF mit Umlauten.</summary>
public static class Schrift
{
    private static readonly Lazy<byte[]> Inhalt = new(() =>
    {
        using var s = typeof(Schrift).Assembly.GetManifestResourceStream("Schriften.LiberationSans-Regular.ttf")
            ?? throw new InvalidOperationException("Schrift Liberation Sans fehlt.");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    });

    public static byte[] Daten => Inhalt.Value;

    /// <summary>Nur druckbare Zeichen aus Latin-1 und Latin Extended-A; andere fehlen der Schrift womöglich.</summary>
    public static string Bereinigen(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            sb.Append(c switch
            {
                '…' => "...",
                '–' or '—' => "-",
                '‘' or '’' => "'",
                '“' or '”' or '„' => "\"",
                '\t' => " ",
                _ when c is >= ' ' and <= '~' or >= ' ' and <= 'ſ' => c.ToString(),
                _ => "?",
            });
        }

        return sb.ToString();
    }
}

/// <summary>
/// PDF (A4) über PdfPig: Titel mit Logo oben rechts, Überschriften, Absätze, Tabellen mit Umbruch in den Zellen,
/// Bilder mit Beschriftung und Fusszeile mit Seitenzahl. Ohne fette Schrift; Gewicht über die Grösse.
/// </summary>
internal sealed class PdfSchreiber : IDokumentSchreiber
{
    private const double Rand = 50;
    private const double Normal = 10;
    private const double Klein = 8.5;

    public byte[] Docx(Dokument dokument) => DocxSchreiber.Schreiben(dokument);

    public byte[] Pdf(Dokument dokument)
    {
        using var lauf = new Lauf(dokument);
        return lauf.Schreiben();
    }

    private sealed class Lauf(Dokument d) : IDisposable
    {
        public void Dispose() => _builder.Dispose();

        private readonly PdfDocumentBuilder _builder = new();
        private readonly List<PdfPageBuilder> _seiten = [];
        private readonly Dictionary<(string, double), double> _breiten = [];
        private PdfDocumentBuilder.AddedFont _schrift = null!;
        private PdfPageBuilder _seite = null!;
        private double _y;

        private double Breite => _seite.PageSize.Width - (2 * Rand);

        public byte[] Schreiben()
        {
            _schrift = _builder.AddTrueTypeFont(Schrift.Daten);
            NeueSeite();
            var logoBreite = 0.0;
            if (d.Logo is { } logo)
            {
                var h = Math.Min(50, logo.Hoehe * 0.75);
                var b = Math.Min(140, h * logo.Breite / logo.Hoehe);
                h = b * logo.Hoehe / logo.Breite;
                BildSetzen(logo, _seite.PageSize.Width - Rand - b, _y - h, b, h);
                logoBreite = b + 10;
            }

            var titelBreite = Breite - logoBreite;
            foreach (var z in Umbrechen(d.Titel, 18, titelBreite))
            {
                Text(z, 18, Rand);
                _y -= 24;
            }

            foreach (var u in d.Untertitel)
            {
                foreach (var z in Umbrechen(u, Normal, titelBreite))
                {
                    Text(z, Normal, Rand);
                    _y -= 14;
                }
            }

            _y = Math.Min(_y, _seite.PageSize.Height - Rand - 60) - 6;
            foreach (var block in d.Bloecke)
            {
                switch (block)
                {
                    case Ueberschrift u:
                        Platz(u.Ebene == 1 ? 60 : 40);
                        _y -= u.Ebene == 1 ? 10 : 6;
                        foreach (var z in Umbrechen(u.Text, u.Ebene == 1 ? 14 : 11.5, Breite))
                        {
                            Platz(18);
                            Text(z, u.Ebene == 1 ? 14 : 11.5, Rand);
                            _y -= u.Ebene == 1 ? 19 : 16;
                        }

                        break;
                    case Absatz a:
                        var g = a.Klein ? Klein : Normal;
                        foreach (var z in Umbrechen(a.Text, g, Breite))
                        {
                            Platz(g + 4);
                            Text(z, g, Rand);
                            _y -= g + 4;
                        }

                        _y -= 4;
                        break;
                    case Tabelle t:
                        TabelleSchreiben(t);
                        break;
                    case Bild b:
                        BildSchreiben(b);
                        break;
                    case Skizze sk:
                        SkizzeSchreiben(sk);
                        break;
                }
            }

            for (var i = 0; i < _seiten.Count; i++)
            {
                var s = _seiten[i];
                s.AddText(Schrift.Bereinigen(d.Fusszeile), 7.5, new PdfPoint(Rand, Rand / 2), _schrift);
                s.AddText($"{i + 1} / {_seiten.Count}", 7.5, new PdfPoint(s.PageSize.Width - Rand - 25, Rand / 2), _schrift);
            }

            return _builder.Build();
        }

        private void NeueSeite()
        {
            _seite = _builder.AddPage(PageSize.A4);
            _seiten.Add(_seite);
            _y = _seite.PageSize.Height - Rand;
        }

        private void Platz(double hoehe)
        {
            if (_y - hoehe < Rand)
            {
                NeueSeite();
            }
        }

        private void Text(string text, double groesse, double x) =>
            _seite.AddText(text, groesse, new PdfPoint(x, _y - groesse), _schrift);

        private double Messen(string text, double groesse)
        {
            if (text.Length == 0)
            {
                return 0;
            }

            if (!_breiten.TryGetValue((text, groesse), out var b))
            {
                var zeichen = _seite.MeasureText(text, groesse, new PdfPoint(0, 0), _schrift);
                b = zeichen.Count == 0 ? 0 : zeichen[^1].EndBaseLine.X - zeichen[0].StartBaseLine.X;
                _breiten[(text, groesse)] = b;
            }

            return b;
        }

        /// <summary>Bricht an Leerzeichen nach Breite um, zu lange Wörter hart; Zeilenumbrüche bleiben.</summary>
        private List<string> Umbrechen(string text, double groesse, double breite)
        {
            var zeilen = new List<string>();
            foreach (var absatz in text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
            {
                var zeile = string.Empty;
                foreach (var roh in Schrift.Bereinigen(absatz).Split(' '))
                {
                    var wort = roh;
                    var neu = zeile.Length == 0 ? wort : zeile + " " + wort;
                    if (Messen(neu, groesse) <= breite)
                    {
                        zeile = neu;
                        continue;
                    }

                    if (zeile.Length > 0)
                    {
                        zeilen.Add(zeile);
                    }

                    while (wort.Length > 1 && Messen(wort, groesse) > breite)
                    {
                        var n = wort.Length - 1;
                        while (n > 1 && Messen(wort[..n], groesse) > breite)
                        {
                            n--;
                        }

                        zeilen.Add(wort[..n]);
                        wort = wort[n..];
                    }

                    zeile = wort;
                }

                zeilen.Add(zeile);
            }

            return zeilen;
        }

        private void TabelleSchreiben(Tabelle t)
        {
            var spalten = Math.Max(t.Kopf?.Count ?? 0, t.Zeilen.Count == 0 ? 0 : t.Zeilen.Max(z => z.Count));
            if (spalten == 0)
            {
                return;
            }

            // Spaltenbreite nach Textlänge, jede Spalte mindestens ein Achtel
            var laengen = Enumerable.Range(0, spalten)
                .Select(i => Math.Clamp(
                    (t.Kopf is { } k && i < k.Count ? k[i].Length : 0) + t.Zeilen.Select(z => i < z.Count ? Math.Min(z[i].Length, 60) : 0).DefaultIfEmpty(0).Max(),
                    6,
                    80))
                .ToArray();
            var summe = laengen.Sum();
            var breiten = laengen.Select(l => Math.Max(Breite / 8, Breite * l / summe)).ToArray();
            var faktor = Breite / breiten.Sum();
            breiten = [.. breiten.Select(b => b * faktor)];

            void Zeile(IReadOnlyList<string> zellen, double groesse, bool kopf)
            {
                var umbrochen = Enumerable.Range(0, spalten).Select(i => Umbrechen(i < zellen.Count ? zellen[i] : string.Empty, groesse, breiten[i] - 6)).ToArray();
                var hoehe = (umbrochen.Max(u => u.Count) * (groesse + 3)) + 5;
                Platz(hoehe);
                var x = Rand;
                for (var i = 0; i < spalten; i++)
                {
                    var y = _y - 2;
                    foreach (var z in umbrochen[i])
                    {
                        _seite.AddText(z, groesse, new PdfPoint(x + 3, y - groesse), _schrift);
                        y -= groesse + 3;
                    }

                    x += breiten[i];
                }

                _y -= hoehe;
                _seite.DrawLine(new PdfPoint(Rand, _y + 1), new PdfPoint(Rand + Breite, _y + 1), kopf ? 0.8 : 0.3);
            }

            if (t.Kopf is { Count: > 0 } kopf)
            {
                Zeile(kopf, Klein, true);
            }

            foreach (var z in t.Zeilen)
            {
                Zeile(z, Klein + 0.5, false);
            }

            _y -= 8;
        }

        private void BildSchreiben(Bild b)
        {
            // Höchstens Seitenbreite und 300 pt hoch, kleine Bilder nicht vergrössern (96 dpi)
            var breite = Math.Min(Breite, b.Breite * 0.75);
            var hoehe = breite * b.Hoehe / b.Breite;
            if (hoehe > 300)
            {
                hoehe = 300;
                breite = hoehe * b.Breite / b.Hoehe;
            }

            Platz(hoehe + 20);
            BildSetzen(b, Rand + ((Breite - breite) / 2), _y - hoehe, breite, hoehe);
            _y -= hoehe + 4;
            if (!string.IsNullOrWhiteSpace(b.Beschriftung))
            {
                foreach (var z in Umbrechen(b.Beschriftung, Klein, Breite))
                {
                    Platz(Klein + 4);
                    var x = Rand + ((Breite - Messen(z, Klein)) / 2);
                    Text(z, Klein, x);
                    _y -= Klein + 4;
                }
            }

            _y -= 8;
        }

        /// <summary>Skizze in voller Breite, höchstens 420 pt hoch, mit Rahmen, Nordpfeil, Massstab und Legende.</summary>
        private void SkizzeSchreiben(Skizze sk)
        {
            var breite = Breite;
            var hoehe = breite * Math.Clamp(sk.Seitenverhaeltnis, 0.2, 2);
            if (hoehe > 420)
            {
                breite = breite * 420 / hoehe;
                hoehe = 420;
            }

            var legendeZeilen = (sk.Legende.Count + 2) / 3;
            Platz(hoehe + 10 + (legendeZeilen * 12));
            var x0 = Rand + ((Breite - breite) / 2);
            var y0 = _y;
            PdfPoint P(double[] p) => new(x0 + (Math.Clamp(p[0], -0.05, 1.05) * breite), y0 - (Math.Clamp(p[1], -0.05, 1.05) * hoehe));

            _seite.DrawRectangle(new PdfPoint(x0, y0 - hoehe), breite, hoehe, 0.6);
            foreach (var e in sk.Elemente)
            {
                Farbe(e.Farbe);
                if (e.Art == Skizzenart.Punkt && e.Punkte.Count > 0)
                {
                    var p = P(e.Punkte[0]);
                    var g = Math.Clamp(e.Staerke, 2, 10);
                    _seite.DrawRectangle(new PdfPoint(p.X - (g / 2), p.Y - (g / 2)), g, g, 0.5, fill: true);
                    if (!string.IsNullOrWhiteSpace(e.Text))
                    {
                        _seite.AddText(Schrift.Bereinigen(e.Text), 6.5, new PdfPoint(p.X + (g / 2) + 2, p.Y - 2), _schrift);
                    }

                    continue;
                }

                for (var i = 1; i < e.Punkte.Count; i++)
                {
                    _seite.DrawLine(P(e.Punkte[i - 1]), P(e.Punkte[i]), Math.Clamp(e.Staerke, 0.3, 6));
                }

                if (e.Art == Skizzenart.Bereich && e.Punkte.Count > 2)
                {
                    _seite.DrawLine(P(e.Punkte[^1]), P(e.Punkte[0]), Math.Clamp(e.Staerke, 0.3, 6));
                }
            }

            _seite.ResetColor();

            // Nordpfeil oben rechts
            var nx = x0 + breite - 14;
            var ny = y0 - 8;
            _seite.DrawLine(new PdfPoint(nx, ny - 22), new PdfPoint(nx, ny - 6), 1.2);
            _seite.DrawLine(new PdfPoint(nx - 4, ny - 11), new PdfPoint(nx, ny - 6), 1.2);
            _seite.DrawLine(new PdfPoint(nx + 4, ny - 11), new PdfPoint(nx, ny - 6), 1.2);
            _seite.AddText("N", 8, new PdfPoint(nx - 2.5, ny - 32), _schrift);

            // Massstab unten links
            if (sk.Massstab is { } m && sk.MassstabAnteil > 0)
            {
                var l = breite * Math.Min(sk.MassstabAnteil, 0.5);
                var my = y0 - hoehe + 10;
                _seite.DrawLine(new PdfPoint(x0 + 10, my), new PdfPoint(x0 + 10 + l, my), 1.5);
                _seite.DrawLine(new PdfPoint(x0 + 10, my - 3), new PdfPoint(x0 + 10, my + 3), 1);
                _seite.DrawLine(new PdfPoint(x0 + 10 + l, my - 3), new PdfPoint(x0 + 10 + l, my + 3), 1);
                _seite.AddText(Schrift.Bereinigen(m), 7, new PdfPoint(x0 + 14 + l, my - 2.5), _schrift);
            }

            _y = y0 - hoehe - 6;
            for (var i = 0; i < sk.Legende.Count; i++)
            {
                var spalte = i % 3;
                if (spalte == 0 && i > 0)
                {
                    _y -= 12;
                }

                var lx = Rand + (spalte * Breite / 3);
                Farbe(sk.Legende[i].Farbe);
                _seite.DrawRectangle(new PdfPoint(lx, _y - 8), 7, 7, 0.5, fill: true);
                _seite.ResetColor();
                _seite.AddText(Schrift.Bereinigen(sk.Legende[i].Text), Klein, new PdfPoint(lx + 11, _y - 7.5), _schrift);
            }

            _y -= sk.Legende.Count > 0 ? 20 : 8;
        }

        private void Farbe(string farbe)
        {
            if (farbe.Length == 7 && farbe[0] == '#'
                && byte.TryParse(farbe.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r)
                && byte.TryParse(farbe.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g)
                && byte.TryParse(farbe.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
            {
                _seite.SetStrokeColor(r, g, b);
                _seite.SetTextAndFillColor(r, g, b);
            }
            else
            {
                _seite.ResetColor();
            }
        }

        private void BildSetzen(Bild b, double x, double y, double breite, double hoehe)
        {
            var rechteck = new PdfRectangle(x, y, x + breite, y + hoehe);
            if (b.Typ == "png")
            {
                _seite.AddPng(b.Daten, rechteck);
            }
            else
            {
                _seite.AddJpeg(b.Daten, rechteck);
            }
        }
    }
}
