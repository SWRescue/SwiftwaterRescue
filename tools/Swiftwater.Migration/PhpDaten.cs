using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Swiftwater.Migration;

/// <summary>Konto im PHP-System (Tabelle <c>users</c>).</summary>
public sealed record PhpKonto(
    int Id, string Anmeldename, string? Name, string? Hash, bool Aktiv, bool WechselNoetig, long? LetzteAnmeldung,
    string? Sprache, string? Geschwindigkeit, string? Foto, string? TotpSchluessel);

public sealed record PhpBenutzerrolle(int Id, string Name, IReadOnlyList<string> Rechte, bool IstAdmin, bool Vorausgewaehlt);

public sealed record PhpGruppe(int Id, string Name, string? Farbe, int Pos, bool Aktiv, bool FarbeBeimNamen, IReadOnlyList<int> Mitglieder);

public sealed record PhpAbwesenheit(int KontoId, long Von, long? Bis, string Art, string? Bemerkung, int? ErfasstVon, long ErfasstAm);

public sealed record PhpFaehigkeit(
    int Id, string Name, string? Beschreibung, string? Kategorie, string Gueltigkeit, int Wert, int Vorwarnung, bool Selbst,
    bool Pflicht, IReadOnlyList<int> Gruppen, IReadOnlyList<int> PflichtGruppen, int? Sortierung, bool Aktiv);

public sealed record PhpAusbildung(int KontoId, int FaehigkeitId, long Datum, string? Bemerkung, int? ErfasstVon, long ErfasstAm);

public sealed record PhpEinsatztyp(
    int Id, string Name, string? Farbe, int Pos, bool Aktiv, bool Geloescht, string? Recht, string? Alarm, bool UebungKritisch,
    bool Aufzeichnung, bool Helikopter, IReadOnlyList<string> FunktionenAus, IReadOnlyList<int> GruppenAus,
    IReadOnlyList<int> GruppenVorauswahl, bool Einzelpersonen, bool FuerAlle, bool Planungen, string? Ton,
    string? StufeNachrichten, string? StufeEnde, int Kategorie, int Bezug);

public sealed record PhpEinrueckoption(int Id, string Code, string Name, bool Standort, bool Aktiv, bool Leitung, bool Zaehlt, int Kategorie);

public sealed record PhpSpezialrolle(int Id, string Name, string? Farbe, bool Leitung, bool Aktiv, bool Posten, bool Nachrichten, bool Funk, int Kategorie);

public sealed record PhpVorlage(int Id, string Name, string? Beschreibung, int? RolleId, double? Breite, double? Laenge, bool Aktiv, string? Kuerzel, string? Farbe);

/// <summary>Alles, was Etappe 3 aus einer PHP-Datenbank übernimmt.</summary>
public sealed record PhpDaten(
    IReadOnlyList<PhpKonto> Konten,
    IReadOnlyList<PhpBenutzerrolle> Benutzerrollen,
    IReadOnlyList<(int KontoId, int RolleId)> Zuweisungen,
    IReadOnlyList<PhpGruppe> Gruppen,
    IReadOnlyList<PhpAbwesenheit> Abwesenheiten,
    IReadOnlyList<PhpFaehigkeit> Faehigkeiten,
    IReadOnlyList<PhpAusbildung> Ausbildungen,
    IReadOnlyList<PhpEinsatztyp> Einsatztypen,
    IReadOnlyList<PhpEinrueckoption> Einrueckoptionen,
    IReadOnlyList<PhpSpezialrolle> Spezialrollen,
    IReadOnlyList<PhpVorlage> Vorlagen,
    IReadOnlyDictionary<string, string> Einstellungen)
{
    /// <summary>
    /// Liest eine SQLite-Datenbank des PHP-Systems nur lesend. Fehlende Spalten älterer Stände gelten als Standardwert,
    /// gelöschte Personen (<c>purged</c>) und entfernte Einträge (<c>removed</c>) werden nicht übernommen.
    /// </summary>
    public static PhpDaten Lesen(string pfad)
    {
        if (!File.Exists(pfad))
        {
            throw new FileNotFoundException($"Die Datenbank «{pfad}» gibt es nicht.", pfad);
        }

        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = pfad, Mode = SqliteOpenMode.ReadOnly }.ToString());
        db.Open();

        var konten = Zeilen(db, "users")
            .Where(z => z.Int("purged") != 1)
            .Select(z => new PhpKonto(
                z.Int("id"), z.Text("username") ?? $"person{z.Int("id")}", z.Text("name"), z.Text("pass_hash"),
                z.Int("active", 1) == 1, z.Int("must_change") == 1, z.Long("last_login"), z.Text("lang"), z.Text("speed_unit"),
                z.Text("photo"), z.Text("totp_secret")))
            .ToList();
        var benutzerrollen = Zeilen(db, "uroles")
            .Select(z => new PhpBenutzerrolle(
                z.Int("id"), z.Text("name") ?? "Rolle", JsonListe<string>(z.Text("perms")), z.Text("sys") == "admin", z.Int("def") == 1))
            .ToList();
        var zuweisungen = Zeilen(db, "user_uroles").Select(z => (z.Int("user_id"), z.Int("urole_id"))).ToList();
        var mitglieder = Zeilen(db, "inc_group_members").ToLookup(z => z.Int("group_id"), z => z.Int("user_id"));
        var gruppen = Zeilen(db, "inc_groups")
            .Select(z => new PhpGruppe(
                z.Int("id"), z.Text("name") ?? "Gruppe", z.Text("color"), z.Int("pos"), z.Int("active", 1) == 1,
                z.Int("show_name", 1) == 1, mitglieder[z.Int("id")].ToList()))
            .ToList();
        var abwesenheiten = Zeilen(db, "absences")
            .Where(z => z.Int("removed") != 1)
            .Select(z => new PhpAbwesenheit(
                z.Int("user_id"), z.Long("from_at") ?? 0, z.Long("until_at"), z.Text("kind") ?? "abs", z.Text("note"),
                z.IntOderNull("created_by"), z.Long("created_at") ?? 0))
            .ToList();
        var faehigkeiten = Zeilen(db, "skills")
            .Select(z => new PhpFaehigkeit(
                z.Int("id"), z.Text("name") ?? "Fähigkeit", z.Text("descr"), z.Text("cat"), z.Text("exp") ?? "none", z.Int("n", 1),
                z.Int("warn", 30), z.Int("self", 1) == 1, z.Int("req") == 1, JsonListe<int>(z.Text("grp")),
                JsonListe<int>(z.Text("req_grp")), z.IntOderNull("sort"), z.Int("active", 1) == 1))
            .ToList();
        var ausbildungen = Zeilen(db, "user_skills")
            .Where(z => z.Int("removed") != 1)
            .Select(z => new PhpAusbildung(
                z.Int("user_id"), z.Int("skill_id"), z.Long("done_at") ?? 0, z.Text("note"), z.IntOderNull("created_by"),
                z.Long("created_at") ?? 0))
            .ToList();
        var typen = Zeilen(db, "inc_kinds")
            .Select(z => new PhpEinsatztyp(
                z.Int("id"), z.Text("name") ?? "Einsatz", z.Text("color"), z.Int("pos"), z.Int("active", 1) == 1, z.Int("deleted") == 1,
                z.Text("perm"), z.Text("alarm"), z.Int("mode_up") == 1, z.Int("rec") == 1, z.Int("air") == 1,
                JsonListe<string>(z.Text("feat_off")), JsonListe<int>(z.Text("grp_off")), JsonListe<int>(z.Text("grp_def")),
                z.Int("persons") == 1, z.Int("open_all") == 1, z.Int("plans") == 1, z.Text("snd"), z.Text("msg_lvl"), z.Text("end_lvl"),
                z.Int("sec"), z.Int("ref", 1)))
            .ToList();
        var optionen = Zeilen(db, "modes")
            .Select(z => new PhpEinrueckoption(
                z.Int("id"), z.Text("code") ?? string.Empty, z.Text("name") ?? "Option", z.Int("share_location", 1) == 1,
                z.Int("active", 1) == 1, z.Int("lead_rights") == 1, z.Int("counts", 1) == 1, z.Int("sec")))
            .ToList();
        var rollen = Zeilen(db, "roles")
            .Select(z => new PhpSpezialrolle(
                z.Int("id"), z.Text("name") ?? "Rolle", z.Text("color"), z.Int("is_lead") == 1, z.Int("active", 1) == 1,
                z.Int("is_post") == 1, z.Int("can_message", 1) == 1, z.Int("can_voice", 1) == 1, z.Int("sec")))
            .ToList();
        var vorlagen = Zeilen(db, "ext_templates")
            .Select(z => new PhpVorlage(
                z.Int("id"), z.Text("name") ?? "Vorlage", z.Text("descr"), z.IntOderNull("role_id"), z.Double("lat"), z.Double("lon"),
                z.Int("active", 1) == 1, z.Text("abbr"), z.Text("color")))
            .ToList();
        var einstellungen = Zeilen(db, "settings")
            .Where(z => z.Text("k") is not null)
            .ToDictionary(z => z.Text("k")!, z => z.Text("v") ?? string.Empty, StringComparer.Ordinal);

        return new PhpDaten(
            konten, benutzerrollen, zuweisungen, gruppen, abwesenheiten, faehigkeiten, ausbildungen, typen, optionen, rollen, vorlagen,
            einstellungen);
    }

    private static List<Zeile> Zeilen(SqliteConnection db, string tabelle)
    {
        using var pruefen = db.CreateCommand();
        pruefen.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$t";
        pruefen.Parameters.AddWithValue("$t", tabelle);
        if (Convert.ToInt64(pruefen.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
        {
            return [];
        }

        using var befehl = db.CreateCommand();
        befehl.CommandText = $"SELECT * FROM \"{tabelle}\"";
        using var leser = befehl.ExecuteReader();
        var liste = new List<Zeile>();
        while (leser.Read())
        {
            var werte = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < leser.FieldCount; i++)
            {
                werte[leser.GetName(i)] = leser.IsDBNull(i) ? null : leser.GetValue(i);
            }

            liste.Add(new Zeile(werte));
        }

        return liste;
    }

    /// <summary>JSON-Liste aus einer Textspalte; Zahlen dürfen auch als Text stehen («["3","5"]»).</summary>
    internal static List<T> JsonListe<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var dokument = JsonDocument.Parse(json);
            if (dokument.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var liste = new List<T>();
            foreach (var element in dokument.RootElement.EnumerateArray())
            {
                var text = element.ValueKind == JsonValueKind.String ? element.GetString() : element.GetRawText();
                if (typeof(T) == typeof(int))
                {
                    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var zahl))
                    {
                        liste.Add((T)(object)zahl);
                    }
                }
                else if (text is not null)
                {
                    liste.Add((T)(object)text);
                }
            }

            return liste;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private sealed class Zeile(Dictionary<string, object?> werte)
    {
        private object? Wert(string spalte) => werte.TryGetValue(spalte, out var w) ? w : null;

        public string? Text(string spalte) => Wert(spalte) switch
        {
            null => null,
            string s => s,
            var w => Convert.ToString(w, CultureInfo.InvariantCulture),
        };

        public long? Long(string spalte) => Wert(spalte) switch
        {
            null => null,
            long l => l,
            var w => long.TryParse(Convert.ToString(w, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) ? l : null,
        };

        public int? IntOderNull(string spalte) => Long(spalte) is { } l ? (int)l : null;

        public int Int(string spalte, int standard = 0) => IntOderNull(spalte) ?? standard;

        public double? Double(string spalte) => Wert(spalte) switch
        {
            null => null,
            double d => d,
            var w => double.TryParse(Convert.ToString(w, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null,
        };
    }
}
