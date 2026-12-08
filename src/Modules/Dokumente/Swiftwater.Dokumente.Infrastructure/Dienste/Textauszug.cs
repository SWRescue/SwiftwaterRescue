using System.Text;
using Swiftwater.Dokumente.Application;
using UglyToad.PdfPig;

namespace Swiftwater.Dokumente.Infrastructure.Dienste;

/// <summary>Liest den Text für die Volltextsuche (DO-04): PDF je Seite mit PdfPig, Text- und CSV-Dateien als eine Seite.</summary>
internal sealed class Textauszug : ITextauszug
{
    private const int SeitenMax = 2000;

    public IReadOnlyList<string> Seiten(byte[] daten, string inhaltstyp)
    {
        if (inhaltstyp == "application/pdf")
        {
            using var pdf = PdfDocument.Open(daten);
            var seiten = new List<string>();
            foreach (var seite in pdf.GetPages())
            {
                if (seiten.Count >= SeitenMax)
                {
                    break;
                }

                seiten.Add(string.Join(' ', seite.GetWords().Select(w => w.Text)));
            }

            return seiten.Exists(s => s.Length > 0) ? seiten : [];
        }

        if (inhaltstyp.StartsWith("text/", StringComparison.Ordinal))
        {
            var text = new UTF8Encoding(false, false).GetString(daten).Replace('\f', ' ');
            return text.Trim().Length > 0 ? [text] : [];
        }

        return [];
    }
}
