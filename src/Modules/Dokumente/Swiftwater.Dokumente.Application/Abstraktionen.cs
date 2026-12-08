using Swiftwater.Dokumente.Domain;

namespace Swiftwater.Dokumente.Application;

/// <summary>Daten der Ablage und der Fotos des Mandanten (Datenbank des Mandanten, Schema «dokumente»).</summary>
public interface IDokumenteSpeicher
{
    Task<IReadOnlyList<Ordner>> OrdnerAsync(CancellationToken ct);

    Task<IReadOnlyList<Dokument>> DokumenteAsync(CancellationToken ct);

    Task<Dokument?> DokumentAsync(Guid id, CancellationToken ct);

    /// <summary>Versionen ohne Inhalt; leer = aller Dokumente.</summary>
    Task<IReadOnlyList<Dateiversion>> VersionenAsync(Guid? dokumentId, CancellationToken ct);

    Task<Dateiinhalt?> InhaltAsync(Guid id, CancellationToken ct);

    /// <summary>Texte der genannten Versionen, die den Begriff enthalten.</summary>
    Task<IReadOnlyList<Dateitext>> TexteSuchenAsync(IReadOnlyCollection<Guid> versionen, string begriff, CancellationToken ct);

    /// <summary>Belegter Speicher der Ablage (Versionen und Dateien der Vorschläge).</summary>
    Task<long> BelegtAsync(CancellationToken ct);

    Task<IReadOnlyList<Lesebestaetigung>> BestaetigungenAsync(Guid? dokumentId, Guid? kontoId, CancellationToken ct);

    Task<IReadOnlyList<Merkeintrag>> MerkeintraegeAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Vorschläge; leer = aller Personen.</summary>
    Task<IReadOnlyList<Vorschlag>> VorschlaegeAsync(Guid? kontoId, bool nurOffen, CancellationToken ct);

    Task<Vorschlag?> VorschlagAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<Externfreigabe>> FreigabenAsync(Guid einsatzId, CancellationToken ct);

    Task<Externfreigabe?> FreigabeAsync(string tokenHash, CancellationToken ct);

    /// <summary>Einstellungen; ohne gespeicherte die Standardwerte (zum Speichern hinzugefügt).</summary>
    Task<Ablageeinstellungen> AblageeinstellungenAsync(CancellationToken ct);

    Task<Fotoeinstellungen> FotoeinstellungenAsync(CancellationToken ct);

    Task<IReadOnlyList<Foto>> FotosAsync(Guid einsatzId, CancellationToken ct);

    Task<Foto?> FotoAsync(Guid id, CancellationToken ct);

    Task<Fotodaten?> FotodatenAsync(Guid id, CancellationToken ct);

    void Hinzufuegen<T>(T eintrag)
        where T : class;

    void Entfernen<T>(T eintrag)
        where T : class;

    /// <summary>Versionen samt Inhalt und Text löschen.</summary>
    Task VersionenLoeschenAsync(IReadOnlyCollection<Guid> versionen, CancellationToken ct);

    /// <summary>Eintrag mit Versionen, Bestätigungen, Merkeinträgen und Freigaben löschen.</summary>
    Task DokumentLoeschenAsync(Guid id, CancellationToken ct);

    /// <summary>Konto gelöscht: Favoriten, zuletzt Geöffnetes, Bestätigungen und Vorschläge der Person entfernen.</summary>
    Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Liest den Text einer Datei für die Suche (PDF je Seite, Text als eine Seite).</summary>
public interface ITextauszug
{
    IReadOnlyList<string> Seiten(byte[] daten, string inhaltstyp);
}

/// <summary>Eine Datei zum Ausliefern.</summary>
/// <param name="Daten">Inhalt.</param>
/// <param name="Inhaltstyp">Inhaltstyp.</param>
/// <param name="Dateiname">Dateiname.</param>
/// <param name="Anzeigen">Im Browser anzeigen (sonst herunterladen).</param>
public sealed record Datei(byte[] Daten, string Inhaltstyp, string Dateiname, bool Anzeigen);
