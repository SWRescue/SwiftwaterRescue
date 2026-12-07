namespace Swiftwater.SharedKernel;

/// <summary>
/// Mandant der laufenden Anfrage bzw. des laufenden Hintergrunddurchlaufs (ADR 0004).
/// Die API setzt ihn aus der Route <c>/api/t/{mandant}</c>; Hintergrunddienste setzen ihn ausdrücklich.
/// </summary>
public interface IMandantKontext
{
    /// <summary>Ob ein Mandant gesetzt ist.</summary>
    bool IstGesetzt { get; }

    /// <summary>Der aktuelle Mandant; wirft, wenn keiner gesetzt ist (Programmierfehler, nie Benutzerfehler).</summary>
    MandantId MandantId { get; }

    /// <summary>Name der Verbindung zur Datenbank des Mandanten (gemeinsam oder eigene).</summary>
    string Verbindungsname { get; }
}

/// <summary>Setzt den Mandanten; nur für die Auflösung in der API und für Hintergrunddienste.</summary>
public interface IMandantKontextSetzen
{
    void Setzen(MandantId mandantId, string verbindungsname);
}
