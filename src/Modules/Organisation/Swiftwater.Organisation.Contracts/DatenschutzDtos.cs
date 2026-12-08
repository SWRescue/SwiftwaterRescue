namespace Swiftwater.Organisation.Contracts;

/// <summary>Eintrag im Verlauf der Auszüge und Exporte (RC-09).</summary>
/// <param name="Id">Kennung des Eintrags.</param>
/// <param name="Zeit">Zeitpunkt der Erstellung.</param>
/// <param name="Art"><c>person</c> (Datenschutzauszug) oder <c>organisation</c> (Datenexport).</param>
/// <param name="Format"><c>pdf</c> oder <c>zip</c>.</param>
/// <param name="Dateien">Mit Sprachaufnahmen, Fotos und Dokumenten.</param>
/// <param name="ErstelltVon">Konto der erstellenden Person.</param>
/// <param name="ErstelltVonName">Name der erstellenden Person zum Zeitpunkt der Erstellung.</param>
/// <param name="Betroffen">Konto der betroffenen Person (nur Auszug).</param>
/// <param name="BetroffenName">Name der betroffenen Person zum Zeitpunkt der Erstellung.</param>
public sealed record DatenschutzauszugDto(
    Guid Id, DateTimeOffset Zeit, string Art, string Format, bool Dateien, Guid ErstelltVon, string? ErstelltVonName, Guid? Betroffen, string? BetroffenName);

/// <summary>Erzeugte Datei eines Auszugs oder Exports.</summary>
public sealed record Exportdownload(byte[] Daten, string Inhaltstyp, string Dateiname);
