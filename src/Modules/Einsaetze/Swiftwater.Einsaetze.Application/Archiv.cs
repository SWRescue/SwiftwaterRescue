using System.Globalization;
using System.Text;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Teile des Einsatzarchivs (LO-22): Einsatzlog und Nachrichten als PDF und CSV, After Action Review als PDF (gesichert
/// oder aktuell) und die Bezeichnungen für das anonyme Archiv.
/// </summary>
public sealed class Einsatzarchivquelle(EinsatzDienst dienst, IDokumentSchreiber schreiber, ITexte texte) : IEinsatzarchivquelle
{
    public static readonly Fehler NichtBeendet = Fehler.Konflikt("archiv.nicht_beendet", "Das Archiv ist erst nach dem Einsatz möglich.");

    public async Task<Result<Einsatzarchivteile>> TeileAsync(Guid einsatzId, bool anonym, string sprache, CancellationToken ct)
    {
        if (await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { } e)
        {
            return EinsatzDienst.NichtGefunden;
        }

        if (e.Laeuft)
        {
            return NichtBeendet;
        }

        var pseudonyme = await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct);
        var p = anonym ? pseudonyme : null;
        string T(string k, IReadOnlyDictionary<string, string>? w = null) => texte.Text(sprache, k, w);

        var typname = e.Typname;
        var meldung = p?.Text(e.Meldung) ?? e.Meldung;
        var kopf = new List<string> { $"{typname} · {Zeit(e.Alarmzeit)}", meldung };
        var dokumente = new List<Exportdatei>();

        // Einsatzlog; die Nachrichten stehen in eigenen Dateien
        var log = (await Reviewhilfe.LogAsync(dienst, e.Id, p, ct)).Where(l => l.Id > 0).ToList();
        var logzeilen = log.Select(l => (IReadOnlyList<string>)[Zeit(l.Zeit), l.Person ?? string.Empty, T("einsatzlog." + l.Art, l.Daten)]).ToList();
        string[] logkopf = [T("review.zeit"), T("review.person"), T("review.eintrag")];
        dokumente.Add(new("dokumente/einsatzlog.pdf", schreiber.Pdf(Dokument(T("archiv.log"), kopf, logkopf, logzeilen, T))));
        dokumente.Add(new("dokumente/einsatzlog.csv", Csv(logkopf, logzeilen)));

        // Nachrichten
        var namen = await dienst.NamenAsync(e.Id, await dienst.Speicher.TeilnahmenAsync([e.Id], ct), ct);
        string Name(Guid id) => p?.Person(id) ?? namen.GetValueOrDefault(id, "?");
        var nachrichten = (await dienst.Speicher.NachrichtenAsync(e.Id, ct)).OrderBy(n => n.Zeit)
            .Select(n => (IReadOnlyList<string>)[Zeit(n.Zeit), Name(n.KontoId), string.Join(", ", n.Empfaenger.Select(Name)), p?.Text(n.Text) ?? n.Text])
            .ToList();
        string[] nkopf = [T("review.zeit"), T("archiv.von"), T("archiv.empfaenger"), T("archiv.text")];
        dokumente.Add(new("dokumente/nachrichten.pdf", schreiber.Pdf(Dokument(T("archiv.nachrichten"), kopf, nkopf, nachrichten, T))));
        dokumente.Add(new("dokumente/nachrichten.csv", Csv(nkopf, nachrichten)));

        // After Action Review: die Sicherung mit Namen, sonst der aktuelle Stand
        if (!anonym && await dienst.Speicher.ReviewsicherungAsync(e.Id, ct) is { } s)
        {
            dokumente.Add(new("dokumente/after-action-review-gesichert.pdf", s.Pdf));
        }
        else if (await dienst.Speicher.ReviewAsync(e.Id, ct) is { } r)
        {
            var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
            var dto = await Reviewhilfe.DtoAsync(dienst, e, r, einrichtung, p, false, false, ct);
            var bilder = await dienst.Speicher.ReviewbilderMitInhaltAsync(e.Id, ct);
            dokumente.Add(new("dokumente/after-action-review.pdf", schreiber.Pdf(Reviewdokument.Bauen(dto, bilder, log, texte, sprache, alleAbschnitte: true))));
        }

        return new Einsatzarchivteile(
            typname,
            meldung,
            e.Alarmzeit,
            e.Beendet,
            e.FuerEinsatzkraefteAnonym,
            pseudonyme.Personen.ToDictionary(),
            pseudonyme.Ersetzungen,
            dokumente);
    }

    private static Dokument Dokument(
        string titel,
        List<string> kopf,
        IReadOnlyList<string> spalten,
        List<IReadOnlyList<string>> zeilen,
        Func<string, IReadOnlyDictionary<string, string>?, string> t) =>
        new(
            titel,
            kopf,
            null,
            [zeilen.Count == 0 ? new Absatz(t("review.keine", null)) : new Tabelle(spalten, zeilen)],
            $"{titel} · {kopf[0]}");

    private static string Zeit(DateTimeOffset zeit) =>
        TimeZoneInfo.ConvertTime(zeit, Zeitzone.Schweiz).ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>CSV mit Strichpunkt und UTF-8-BOM.</summary>
    internal static byte[] Csv(IReadOnlyList<string> kopf, IEnumerable<IReadOnlyList<string>> zeilen)
    {
        static string Feld(string s) =>
            s.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : s;
        var sb = new StringBuilder();
        sb.AppendJoin(';', kopf.Select(Feld)).Append("\r\n");
        foreach (var z in zeilen)
        {
            sb.AppendJoin(';', z.Select(Feld)).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }
}
