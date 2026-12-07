namespace Swiftwater.Einsatzkonfiguration.Domain;

/// <summary>Startwerte einer neuen Organisation, wie in der PHP-Version.</summary>
public static class Startwerte
{
    private static readonly EinsatztypDaten Vorlage = new(
        null, null, Kategorie.Primaer, Alarmstufe.Kritisch, null, null, false, false, false, false, false, false, Bezug.Kein, null, [], [], [], [], true);

    public static IReadOnlyList<Einsatztyp> Einsatztypen() =>
    [
        Einsatztyp.Anlegen(Vorlage with { Name = "Einsatz", Farbe = "#ff4d2e" }, 1).Wert,
        Einsatztyp.Anlegen(Vorlage with { Name = "Übung", Farbe = "#1d7fd1", Alarmstufe = Alarmstufe.Normal, UebungsmodusKritisch = true, Einzelpersonen = true, FuerAlleSichtbar = true, Planungen = true, Aufzeichnung = true }, 2).Wert,
    ];

    public static IReadOnlyList<Einrueckoption> Einrueckoptionen()
    {
        var liste = new (string Code, string Name, Kategorie Kategorie, bool Standort, bool Leitung, bool Zaehlt)[]
        {
            ("base", "Anfahrt via Stützpunkt", Kategorie.Primaer, true, false, true),
            ("direct", "Anfahrt direkt", Kategorie.Primaer, true, false, true),
            ("logistics", "Logistik", Kategorie.Primaer, true, false, true),
            ("coordinator", "Koordinator KP Rück", Kategorie.Primaer, false, true, false),
            ("s_site", "Vor Ort", Kategorie.Sekundaer, true, false, true),
            ("s_support", "Unterstützung (ohne Standort)", Kategorie.Sekundaer, false, false, true),
            ("s_lead", "Leitung Sekundäreinsatz", Kategorie.Sekundaer, true, true, true),
            ("f_site", "Vor Ort", Kategorie.FreiesEreignis, true, false, true),
            ("f_support", "Unterstützung (ohne Standort)", Kategorie.FreiesEreignis, false, false, true),
            ("f_lead", "Leitung Ereignis", Kategorie.FreiesEreignis, true, true, true),
        };
        return [.. liste.Select((o, i) => Einrueckoption.Anlegen(o.Code, o.Name, o.Kategorie, o.Standort, o.Leitung, o.Zaehlt, i + 1).Wert)];
    }

    public static IReadOnlyList<Spezialrolle> Spezialrollen()
    {
        var liste = new (string Name, string Farbe, Kategorie Kategorie, bool Leitung, bool Posten)[]
        {
            ("Einsatzleitung", "#d62828", Kategorie.Primaer, true, false),
            ("Rettungsboot", "#1d7fd1", Kategorie.Primaer, false, false),
            ("Rettungsschlitten", "#e6a100", Kategorie.Primaer, false, false),
            ("Sicherungs- und Beobachtungsposten", "#2a9d5c", Kategorie.Primaer, false, true),
            ("Abschnittsleitung", "#d62828", Kategorie.Sekundaer, true, false),
            ("Suchtrupp Ufer", "#1d7fd1", Kategorie.Sekundaer, false, false),
            ("Suchtrupp Boot", "#e6a100", Kategorie.Sekundaer, false, false),
            ("Beobachtungsposten", "#2a9d5c", Kategorie.Sekundaer, false, true),
            ("Ereignisleitung", "#d62828", Kategorie.FreiesEreignis, true, false),
            ("Posten", "#2a9d5c", Kategorie.FreiesEreignis, false, true),
        };
        return [.. liste.Select((r, i) => Spezialrolle.Anlegen(r.Name, r.Farbe, r.Kategorie, r.Leitung, r.Posten, true, true, i + 1).Wert)];
    }
}
