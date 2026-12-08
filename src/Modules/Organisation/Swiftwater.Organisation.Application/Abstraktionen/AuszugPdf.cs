namespace Swiftwater.Organisation.Application.Abstraktionen;

/// <summary>Abschnitt eines PDF: Überschrift und Zeilen; <c>null</c> in den Zeilen ergibt einen Abstand.</summary>
public sealed record PdfAbschnitt(string Titel, IReadOnlyList<string?> Zeilen);

/// <summary>Inhalt eines einfachen PDF für Auszug und Übersicht (RC-07, RC-08).</summary>
public sealed record PdfInhalt(string Titel, IReadOnlyList<string> Kopf, IReadOnlyList<PdfAbschnitt> Abschnitte);

/// <summary>Schreibt ein PDF; umgesetzt in der Infrastruktur.</summary>
public interface IAuszugPdf
{
    byte[] Erstellen(PdfInhalt inhalt);
}
