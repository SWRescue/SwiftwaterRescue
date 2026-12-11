using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Swiftwater.Assistent.Contracts;
using Swiftwater.Assistent.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Assistent.Application;

public sealed record AssistentFragenBefehl(Guid Akteur, AssistentAnfrageDto Daten);

/// <summary>
/// Auftrag an den Assistenten (AI-02, AI-03, AI-05, AI-08): prüft Freigabe, Grenzen und Rechte (über die Datenquelle),
/// schickt die Daten gefiltert an das Modell und liefert einen Vorschlag, der erst mit «Übernehmen» gilt.
/// </summary>
public sealed class AssistentFragen(
    IAssistentSpeicher speicher,
    ISprachmodell modell,
    IGeheimnisschutz geheimnis,
    IRollenVerzeichnis rollen,
    IBerechtigungen berechtigungen,
    IEnumerable<IAssistentquelle> quellen,
    IApplikationslog log,
    TimeProvider zeit) : IHandler<AssistentFragenBefehl, AssistentAntwortDto>
{
    internal const int MaxText = 2000;
    internal const int MaxVerlauf = 10;
    internal const int MaxDaten = 120_000;

    private static readonly JsonSerializerOptions Kompakt = new() { WriteIndented = false, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly Dictionary<string, string> Aufgaben = new(StringComparer.Ordinal)
    {
        [Assistentfunktionen.Lage] =
            "Fasse die aktuelle Lage des Einsatzes knapp zusammen: Stand, eingesetzte Personen und Mittel, Suchgebiet und abgesuchte Strecken, offene Punkte. Schlage danach die nächsten sinnvollen Schritte vor.",
        [Assistentfunktionen.Log] =
            "Fasse das Einsatzlog chronologisch und knapp zusammen. Hebe wichtige Ereignisse, Entscheide und Wendepunkte hervor.",
        [Assistentfunktionen.Review] =
            "Formuliere Entwürfe für die noch leeren Felder des After Action Reviews auf Grund der Einsatzdaten. Erfinde keine Tatsachen; wo die Daten nicht reichen, lass das Feld weg. Antworte ausschliesslich mit einem JSON-Objekt, dessen Schlüssel die Feldkennungen und dessen Werte die Texte sind.",
        [Assistentfunktionen.Statistik] =
            "Werte die Einsatzstatistik aus: Entwicklungen, Auffälligkeiten und mögliche Hinweise für die Ausbildung und Planung.",
        [Assistentfunktionen.Uebung] =
            "Schlage passende Übungselemente für die geplante Übung vor, mit kurzer Begründung.",
    };

    public async Task<Result<AssistentAntwortDto>> Handle(AssistentFragenBefehl befehl, CancellationToken ct)
    {
        var d = befehl.Daten;
        var funktion = d.Funktion ?? string.Empty;
        if (!Assistentfunktionen.Alle.Contains(funktion))
        {
            return Fehler.Validierung("assistent.funktion", "Unbekannte Funktion.");
        }

        var frage = (d.Frage ?? string.Empty).Trim();
        var wunsch = (d.Wunsch ?? string.Empty).Trim();
        var verlauf = d.Verlauf ?? [];
        if (frage.Length > MaxText || wunsch.Length > MaxText || verlauf.Count > MaxVerlauf
            || verlauf.Any(v => (v.Frage?.Length ?? 0) > MaxText || (v.Antwort?.Length ?? 0) > 4 * MaxText))
        {
            return Fehler.Validierung("assistent.zu_lang", "Die Anfrage ist zu lang.");
        }

        var istFrage = funktion == Assistentfunktionen.Frage;
        if (istFrage && frage.Length == 0)
        {
            return Fehler.Validierung("assistent.frage", "Bitte eine Frage eingeben.");
        }

        if (istFrage && d.Begleitend)
        {
            return Fehler.Validierung("assistent.begleitend", "Freie Fragen gibt es nur auf Abruf.");
        }

        var e = await speicher.EinstellungenAsync(ct);
        if (!e.Bereit)
        {
            return Fehler.Konflikt("assistent.nicht_bereit", "Der AI-Assistent ist nicht eingeschaltet.");
        }

        // Daten der Ansicht; die Quelle prüft die Rechte wie die Ansicht selbst
        var datenfunktion = istFrage ? d.Ueber : funktion;
        if (istFrage && datenfunktion is not (null or "" or Assistentfunktionen.Lage or Assistentfunktionen.Log or Assistentfunktionen.Review or Assistentfunktionen.Statistik))
        {
            return Fehler.Validierung("assistent.ueber", "Unbekannte Ansicht.");
        }

        Assistentdaten? daten = null;
        if (!string.IsNullOrEmpty(datenfunktion))
        {
            var quelle = quellen.FirstOrDefault(q => q.Funktionen.Contains(datenfunktion));
            if (quelle is null)
            {
                return Fehler.NichtGefunden("assistent.nicht_verfuegbar", "Diese Funktion ist noch nicht verfügbar.");
            }

            var r = await quelle.DatenAsync(new Assistentkontext(befehl.Akteur, datenfunktion, d.EinsatzId, d.Meine), ct);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }

            daten = r.Wert;
        }

        // Freigabe: Bereich und Spezialrolle aus der Ansicht, eigene Wahl senkt nur
        var bereich = daten?.Bereich ?? Freigaberegeln.Verwaltung;
        var b = await berechtigungen.ImMandantAsync(befehl.Akteur, ct);
        var meine = await rollen.RollenVonAsync(befehl.Akteur, ct);
        var wahl = (await speicher.WahlAsync(befehl.Akteur, false, ct))?.Wahl ?? new Dictionary<string, Modus>();
        var modus = Freigaberegeln.MitWahl(Freigaberegeln.Modus(e.Freigaben, meine, b.IstSystemadministrator, daten?.Spezialrolle, funktion, bereich), wahl, funktion);
        if (modus == Modus.Aus || (d.Begleitend && modus != Modus.Begleitend))
        {
            return Fehler.Verboten("assistent.aus", "Der Assistent ist für diese Funktion nicht freigegeben.");
        }

        if (daten?.Felder is { Count: 0 })
        {
            return Fehler.Konflikt("assistent.keine_felder", "Alle Felder sind bereits ausgefüllt.");
        }

        // Grenzen pro Tag (AI-06)
        var jetzt = zeit.GetUtcNow();
        var heute = AssistentVerwaltung.HeuteAb(jetzt);
        if (e.ProTag > 0 && await speicher.AnzahlAsync(heute, null, ct) >= e.ProTag)
        {
            return Fehler.ZuViele("assistent.limit_tag", "Die Anfragen für heute sind aufgebraucht.");
        }

        if (e.ProPersonTag > 0 && await speicher.AnzahlAsync(heute, befehl.Akteur, ct) >= e.ProPersonTag)
        {
            return Fehler.ZuViele("assistent.limit_person", "Deine Anfragen für heute sind aufgebraucht.");
        }

        // Datenschutz des Einsatztyps (AI-05); Verwaltung immer mit Ersetzen und Runden
        var schutz = Guid.TryParse(bereich, out var typ) ? e.DatenschutzVon(typ) : Datenschutz.Standard(Guid.Empty);
        var filter = new Datenschutzfilter(daten?.Namen ?? [], schutz.NamenErsetzen);
        if (daten is not null && schutz.KoordinatenRunden)
        {
            Datenschutzfilter.Runden(daten.Daten);
        }

        if (daten is not null)
        {
            filter.Ersetzen(daten.Daten);
        }

        var system = System(funktion, d.Sprache, filter.Aktiv);
        var nachrichten = new List<Sprachnachricht>();
        foreach (var v in verlauf.Where(v => !string.IsNullOrWhiteSpace(v.Frage) && !string.IsNullOrWhiteSpace(v.Antwort)))
        {
            nachrichten.Add(new("user", filter.Ersetzen(v.Frage)));
            nachrichten.Add(new("assistant", filter.Ersetzen(v.Antwort)));
        }

        nachrichten.Add(new("user", Auftrag(funktion, daten, filter.Ersetzen(wunsch), filter.Ersetzen(frage), nachrichten.Count > 0)));

        var antwort = await modell.FragenAsync(AssistentVerwaltung.Zugang(e, geheimnis, e.Antwortlaenge), system, nachrichten, ct);
        speicher.Hinzufuegen(Assistentnutzung.Neu(befehl.Akteur, jetzt, funktion, antwort.Ok, antwort.Eingabe, antwort.Ausgabe));
        await speicher.SpeichernAsync(ct);
        if (!antwort.Ok)
        {
            await log.SchreibenAsync(Logstufe.Warnung, "assistent", $"Anfrage an den AI-Anbieter fehlgeschlagen ({antwort.Fehlercode}).", befehl.Akteur, ct);
            return Fehler.Konflikt(antwort.Fehlercode ?? "assistent.fehler", "Der AI-Anbieter hat nicht geantwortet.");
        }

        var leer = funktion == Assistentfunktionen.Review ? daten?.Felder : null;
        var felder = leer is null ? null : Felder(antwort.Text, leer, filter);
        var text = felder is { Count: > 0 }
            ? string.Join("\n\n", felder.Select(x => $"{leer!.First(y => y.Id == x.Key).Bezeichnung}: {x.Value}"))
            : filter.Zurueck(antwort.Text.Trim());
        return new AssistentAntwortDto(text, felder, filter.Aktiv, e.Modell);
    }

    /// <summary>Systemanweisung: Rolle, Sprache und Grenzen.</summary>
    internal static string System(string funktion, string? sprache, bool anonymisiert)
    {
        var s = Sprache(sprache);
        var text = "Du bist der Assistent einer Einsatzgruppe der Wasserrettung (Suche nach Personen in Fliessgewässern). "
            + $"Antworte sachlich, knapp und auf {s}. Stütze dich nur auf die mitgeschickten Daten und kennzeichne Annahmen. "
            + "Deine Antwort ist ein Vorschlag; die Verantwortung bleibt bei der Einsatzleitung.";
        if (anonymisiert)
        {
            text += " Personen sind mit Bezeichnungen wie «Person 1» benannt; verwende genau diese Bezeichnungen.";
        }

        if (funktion == Assistentfunktionen.Review)
        {
            text += " Antworte nur mit gültigem JSON, ohne Markdown.";
        }

        return text;
    }

    /// <summary>Auftrag mit Daten als JSON; Folgefragen ohne erneute Aufgabe.</summary>
    internal static string Auftrag(string funktion, Assistentdaten? daten, string wunsch, string frage, bool folge)
    {
        var teile = new List<string>();
        if (funktion == Assistentfunktionen.Frage)
        {
            teile.Add(frage);
        }
        else if (!folge)
        {
            teile.Add(Aufgaben.GetValueOrDefault(funktion) ?? string.Empty);
            if (daten?.Felder is { } felder)
            {
                teile.Add("Leere Felder:\n" + string.Join('\n', felder.Select(f => $"- {f.Id}: {f.Bezeichnung}{(string.IsNullOrEmpty(f.Hinweis) ? string.Empty : $" ({f.Hinweis})")}")));
            }
        }

        if (wunsch.Length > 0)
        {
            teile.Add("Zusätzlicher Wunsch: " + wunsch);
        }

        if (daten is not null && !folge)
        {
            var json = daten.Daten.ToJsonString(Kompakt);
            if (json.Length > MaxDaten)
            {
                json = json[..MaxDaten] + " …(gekürzt)";
            }

            teile.Add("Daten (JSON):\n" + json);
        }

        return string.Join("\n\n", teile.Where(t => t.Length > 0));
    }

    /// <summary>Liest das JSON-Objekt der Feldentwürfe; nur bekannte, leere Felder.</summary>
    internal static Dictionary<string, string>? Felder(string text, IReadOnlyList<Assistentfeld> felder, Datenschutzfilter filter)
    {
        var start = text.IndexOf('{', StringComparison.Ordinal);
        var ende = text.LastIndexOf('}');
        if (start < 0 || ende <= start)
        {
            return null;
        }

        try
        {
            if (JsonNode.Parse(text[start..(ende + 1)]) is not JsonObject o)
            {
                return null;
            }

            var ids = felder.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
            var ergebnis = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (k, v) in o)
            {
                if (ids.Contains(k) && v is JsonValue w && w.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s))
                {
                    ergebnis[k] = filter.Zurueck(s.Trim());
                }
            }

            return ergebnis;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Sprache(string? sprache) => sprache switch
    {
        "en" => "Englisch",
        "fr" => "Französisch",
        "it" => "Italienisch",
        _ => "Deutsch (Schweizer Rechtschreibung, «ss» statt «ß»)",
    };
}
