using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Infrastructure.Dokumente;

/// <summary>
/// Word-Dokument (.docx, Office Open XML) ohne Bibliothek: Formatvorlagen für Titel und Überschriften,
/// Absätze, Tabellen mit Rahmen, Bilder mit Beschriftung, Logo oben rechts und Fusszeile mit Seitenzahl.
/// </summary>
internal static class DocxSchreiber
{
    private const long EmuJePixel = 9525;

    /// <summary>Nutzbare Breite auf A4 mit 2 cm Rand in EMU (17 cm).</summary>
    private const long MaxBreite = 6120000;

    public static byte[] Schreiben(Dokument d)
    {
        var bilder = new List<(string Id, Bild Bild)>();
        var body = new StringBuilder();

        string BildId(Bild b)
        {
            var id = $"rBild{bilder.Count + 1}";
            bilder.Add((id, b));
            return id;
        }

        if (d.Logo is { } logo)
        {
            var (b, h) = Groesse(logo, 1600000, 600000);
            body.Append("<w:p><w:pPr><w:jc w:val=\"right\"/></w:pPr><w:r>").Append(Zeichnung(BildId(logo), bilder.Count, b, h)).Append("</w:r></w:p>");
        }

        body.Append(Absatz(d.Titel, "Title"));
        foreach (var u in d.Untertitel)
        {
            body.Append(Absatz(u, null));
        }

        foreach (var block in d.Bloecke)
        {
            switch (block)
            {
                case Ueberschrift u:
                    body.Append(Absatz(u.Text, u.Ebene == 1 ? "Heading1" : "Heading2"));
                    break;
                case Absatz a:
                    body.Append(Absatz(a.Text, a.Klein ? "Klein" : null));
                    break;
                case Tabelle t:
                    body.Append(TabelleXml(t));
                    break;
                case Skizze sk:
                    body.Append(Absatz(sk.Ersatz, "Klein"));
                    break;
                case Bild bild:
                    var (b, h) = Groesse(bild, MaxBreite, 4000000);
                    body.Append("<w:p><w:pPr><w:jc w:val=\"center\"/></w:pPr><w:r>").Append(Zeichnung(BildId(bild), bilder.Count, b, h)).Append("</w:r></w:p>");
                    if (!string.IsNullOrWhiteSpace(bild.Beschriftung))
                    {
                        body.Append(Absatz(bild.Beschriftung, "Beschriftung"));
                    }

                    break;
            }
        }

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void Datei(string pfad, string inhalt)
            {
                using var s = zip.CreateEntry(pfad, CompressionLevel.Optimal).Open();
                var bytes = new UTF8Encoding(false).GetBytes(inhalt);
                s.Write(bytes);
            }

            Datei("[Content_Types].xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                <Default Extension="xml" ContentType="application/xml"/>
                <Default Extension="png" ContentType="image/png"/>
                <Default Extension="jpeg" ContentType="image/jpeg"/>
                <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
                <Override PartName="/word/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"/>
                <Override PartName="/word/footer1.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml"/>
                </Types>
                """);
            Datei("_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
                </Relationships>
                """);
            var rels = new StringBuilder("""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rStile" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
                <Relationship Id="rFuss" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer" Target="footer1.xml"/>
                """);
            var nr = 0;
            foreach (var (id, bild) in bilder)
            {
                var name = $"media/bild{++nr}.{bild.Typ}";
                rels.Append(CultureInfo.InvariantCulture, $"<Relationship Id=\"{id}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"{name}\"/>");
                using var s = zip.CreateEntry("word/" + name, CompressionLevel.NoCompression).Open();
                s.Write(bild.Daten);
            }

            rels.Append("</Relationships>");
            Datei("word/_rels/document.xml.rels", rels.ToString());
            Datei("word/styles.xml", Stile);
            Datei("word/footer1.xml", $"""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <w:ftr xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:p><w:pPr><w:pStyle w:val="Klein"/><w:tabs><w:tab w:val="right" w:pos="9638"/></w:tabs></w:pPr><w:r><w:t xml:space="preserve">{X(d.Fusszeile)}</w:t></w:r><w:r><w:tab/></w:r><w:r><w:fldChar w:fldCharType="begin"/></w:r><w:r><w:instrText xml:space="preserve"> PAGE </w:instrText></w:r><w:r><w:fldChar w:fldCharType="separate"/></w:r><w:r><w:t>1</w:t></w:r><w:r><w:fldChar w:fldCharType="end"/></w:r></w:p></w:ftr>
                """);
            Datei("word/document.xml", $"""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"><w:body>{body}<w:sectPr><w:footerReference w:type="default" r:id="rFuss"/><w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1134" w:right="1134" w:bottom="1134" w:left="1134" w:header="567" w:footer="567" w:gutter="0"/></w:sectPr></w:body></w:document>
                """);
        }

        return ms.ToArray();
    }

    private const string Stile = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
        <w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii="Arial" w:hAnsi="Arial" w:cs="Arial"/><w:sz w:val="20"/><w:lang w:val="de-CH"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after="80"/></w:pPr></w:pPrDefault></w:docDefaults>
        <w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/></w:style>
        <w:style w:type="paragraph" w:styleId="Title"><w:name w:val="Title"/><w:basedOn w:val="Normal"/><w:pPr><w:spacing w:after="120"/></w:pPr><w:rPr><w:b/><w:sz w:val="36"/></w:rPr></w:style>
        <w:style w:type="paragraph" w:styleId="Heading1"><w:name w:val="heading 1"/><w:basedOn w:val="Normal"/><w:pPr><w:keepNext/><w:spacing w:before="240" w:after="80"/><w:outlineLvl w:val="0"/></w:pPr><w:rPr><w:b/><w:sz w:val="28"/></w:rPr></w:style>
        <w:style w:type="paragraph" w:styleId="Heading2"><w:name w:val="heading 2"/><w:basedOn w:val="Normal"/><w:pPr><w:keepNext/><w:spacing w:before="160" w:after="60"/><w:outlineLvl w:val="1"/></w:pPr><w:rPr><w:b/><w:sz w:val="22"/></w:rPr></w:style>
        <w:style w:type="paragraph" w:styleId="Klein"><w:name w:val="Klein"/><w:basedOn w:val="Normal"/><w:rPr><w:color w:val="555555"/><w:sz w:val="16"/></w:rPr></w:style>
        <w:style w:type="paragraph" w:styleId="Beschriftung"><w:name w:val="caption"/><w:basedOn w:val="Normal"/><w:pPr><w:jc w:val="center"/></w:pPr><w:rPr><w:i/><w:sz w:val="16"/></w:rPr></w:style>
        <w:style w:type="table" w:styleId="Gitter"><w:name w:val="Gitter"/><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="4" w:color="999999"/><w:left w:val="single" w:sz="4" w:color="999999"/><w:bottom w:val="single" w:sz="4" w:color="999999"/><w:right w:val="single" w:sz="4" w:color="999999"/><w:insideH w:val="single" w:sz="4" w:color="999999"/><w:insideV w:val="single" w:sz="4" w:color="999999"/></w:tblBorders><w:tblCellMar><w:left w:w="80" w:type="dxa"/><w:right w:w="80" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
        </w:styles>
        """;

    /// <summary>XML-sicherer Text; Steuerzeichen ausser Zeilenumbruch fallen weg.</summary>
    private static string X(string text) =>
        SecurityElement.Escape(new string([.. text.Where(c => c is '\n' or >= ' ' && !char.IsSurrogate(c) || char.IsSurrogate(c))])) ?? string.Empty;

    private static string Laeufe(string text, bool fett = false)
    {
        var sb = new StringBuilder();
        var zeilen = text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < zeilen.Length; i++)
        {
            sb.Append("<w:r>");
            if (fett)
            {
                sb.Append("<w:rPr><w:b/></w:rPr>");
            }

            if (i > 0)
            {
                sb.Append("<w:br/>");
            }

            sb.Append("<w:t xml:space=\"preserve\">").Append(X(zeilen[i])).Append("</w:t></w:r>");
        }

        return sb.ToString();
    }

    private static string Absatz(string text, string? stil) =>
        $"<w:p>{(stil is null ? string.Empty : $"<w:pPr><w:pStyle w:val=\"{stil}\"/></w:pPr>")}{Laeufe(text)}</w:p>";

    private static string TabelleXml(Tabelle t)
    {
        var sb = new StringBuilder("<w:tbl><w:tblPr><w:tblStyle w:val=\"Gitter\"/><w:tblW w:w=\"5000\" w:type=\"pct\"/></w:tblPr>");
        void Zeile(IReadOnlyList<string> zellen, bool kopf)
        {
            sb.Append("<w:tr>");
            if (kopf)
            {
                sb.Append("<w:trPr><w:tblHeader/></w:trPr>");
            }

            foreach (var z in zellen)
            {
                sb.Append("<w:tc><w:tcPr><w:tcW w:w=\"0\" w:type=\"auto\"/></w:tcPr><w:p><w:pPr><w:spacing w:after=\"0\"/></w:pPr>").Append(Laeufe(z, kopf)).Append("</w:p></w:tc>");
            }

            sb.Append("</w:tr>");
        }

        if (t.Kopf is { Count: > 0 } k)
        {
            Zeile(k, true);
        }

        var spalten = Math.Max(t.Kopf?.Count ?? 0, t.Zeilen.Count == 0 ? 1 : t.Zeilen.Max(z => z.Count));
        foreach (var z in t.Zeilen)
        {
            Zeile([.. z, .. Enumerable.Repeat(string.Empty, Math.Max(0, spalten - z.Count))], false);
        }

        // Word verlangt nach einer Tabelle einen Absatz
        return sb.Append("</w:tbl><w:p/>").ToString();
    }

    private static (long Breite, long Hoehe) Groesse(Bild b, long maxBreite, long maxHoehe)
    {
        double breite = b.Breite * EmuJePixel;
        double hoehe = b.Hoehe * EmuJePixel;
        var faktor = Math.Min(1, Math.Min(maxBreite / breite, maxHoehe / hoehe));
        return ((long)(breite * faktor), (long)(hoehe * faktor));
    }

    private static string Zeichnung(string relId, int nr, long breite, long hoehe) =>
        $"<w:drawing><wp:inline><wp:extent cx=\"{breite}\" cy=\"{hoehe}\"/><wp:docPr id=\"{nr}\" name=\"Bild {nr}\"/>"
        + "<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic>"
        + $"<pic:nvPicPr><pic:cNvPr id=\"{nr}\" name=\"Bild {nr}\"/><pic:cNvPicPr/></pic:nvPicPr>"
        + $"<pic:blipFill><a:blip r:embed=\"{relId}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>"
        + $"<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{breite}\" cy=\"{hoehe}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr>"
        + "</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing>";
}
