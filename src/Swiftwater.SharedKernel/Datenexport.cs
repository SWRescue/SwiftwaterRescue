namespace Swiftwater.SharedKernel;

/// <summary>Eine exportierte Tabelle eines Moduls; Zellen sind Zahlen, Texte, Wahrheitswerte, Zeitpunkte oder <c>null</c>.</summary>
public sealed record Exporttabelle(string Modul, string Name, IReadOnlyList<string> Spalten, IReadOnlyList<IReadOnlyList<object?>> Zeilen);

/// <summary>Eine Datei im Export, z. B. eine Sprachaufnahme oder ein Foto; die Tabelle verweist mit dem Pfad darauf.</summary>
public sealed record Exportdatei(string Pfad, byte[] Inhalt);

/// <summary>Daten eines Moduls für Datenschutzauszug und Datenexport (RC-07, RC-08).</summary>
public sealed record Exportteil(IReadOnlyList<Exporttabelle> Tabellen, IReadOnlyList<Exportdatei> Dateien)
{
    public static readonly Exportteil Leer = new([], []);
}

/// <summary>Umfang eines Exports.</summary>
/// <param name="Person">Konto der betroffenen Person für den Auszug; <c>null</c> für den Export der ganzen Organisation.</param>
/// <param name="Dateien">Binärdaten (Sprachaufnahmen, Fotos, Dokumente) als Dateien mitliefern.</param>
/// <param name="Einsatz">Nur die Daten dieses Einsatzes (Sicherung vor dem Anonymisieren, LO-23); Konten kommen ganz mit.</param>
public sealed record Exportumfang(Guid? Person, bool Dateien, Guid? Einsatz = null);

/// <summary>Tabelle, die nie in Auszug oder Export kommt (z. B. die Einsatzsicherungen, LO-23).</summary>
public interface INichtExportiert;

/// <summary>
/// Liefert die Daten eines Moduls im aktuellen Mandanten, ohne Passwörter, Schlüssel und Zugangstoken (RC-07, RC-08).
/// Mehrere Registrierungen; das Modul Organisation sammelt sie über <c>IEnumerable&lt;IDatenexport&gt;</c>.
/// </summary>
public interface IDatenexport
{
    Task<Exportteil> ExportierenAsync(Exportumfang umfang, CancellationToken ct);
}
