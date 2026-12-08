using System.Globalization;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Datenschutz;

/// <summary>Datenschutzauszug einer Person als PDF oder ZIP (RC-07, Recht «dsar»).</summary>
public sealed record DatenschutzauszugBefehl(Guid Akteur, Guid Person, string Format);

/// <summary>Datenexport der Organisation als ZIP oder Übersicht als PDF (RC-08, Recht «dsar_org»).</summary>
public sealed record DatenexportBefehl(Guid Akteur, string Format, bool Dateien);

/// <summary>Verlauf der Auszüge und Exporte (RC-09).</summary>
public sealed record DatenschutzverlaufAbfrage;

public sealed class DatenschutzHandler(
    IOrganisationSpeicher speicher,
    IEnumerable<IDatenexport> module,
    IMitgliederVerzeichnis mitglieder,
    IAuszugPdf pdf,
    IApplikationslog log,
    TimeProvider zeit)
    : IHandler<DatenschutzauszugBefehl, Exportdownload>,
      IHandler<DatenexportBefehl, Exportdownload>,
      IHandler<DatenschutzverlaufAbfrage, IReadOnlyList<DatenschutzauszugDto>>
{
    /// <summary>Längster Wert einer Zelle im PDF; längere (z. B. Bilder als data-URL) werden gekürzt.</summary>
    private const int PdfWertMax = 300;

    public async Task<Result<Exportdownload>> Handle(DatenschutzauszugBefehl anfrage, CancellationToken ct)
    {
        if (!Datenschutzauszug.Formate.Contains(anfrage.Format))
        {
            return Fehler.Validierung("datenschutz.format", "Format muss pdf oder zip sein.");
        }

        var personen = await mitglieder.ImMandantAsync(ct);
        if (personen.FirstOrDefault(p => p.KontoId == anfrage.Person) is not { } person)
        {
            return Fehler.NichtGefunden("datenschutz.person_unbekannt", "Die Person gehört nicht zur Organisation.");
        }

        var jetzt = zeit.GetUtcNow();
        var (tabellen, dateien) = await SammelnAsync(new Exportumfang(anfrage.Person, Dateien: true), ct);
        var datum = jetzt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var name = $"datenschutzauszug-{Exportpaket.Dateiname(person.Anmeldename)}-{datum}";
        var kopf = new List<string> { $"Person: {person.Name} ({person.Anmeldename})", $"Erstellt: {Zeit(jetzt)}" };
        Exportdownload datei = anfrage.Format == "zip"
            ? new(
                Exportpaket.Zip(tabellen, dateien, Uebersicht("person", jetzt, person.Name, tabellen, dateien), standorte: true),
                "application/zip",
                name + ".zip")
            : new(pdf.Erstellen(new PdfInhalt("Datenschutzauszug", kopf, tabellen.Select(Abschnitt).ToList())), "application/pdf", name + ".pdf");

        await VerlaufAsync(Datenschutzauszug.ArtPerson, anfrage.Format, true, anfrage.Akteur, personen, person, jetzt, ct);
        await log.SchreibenAsync(Logstufe.Info, "datenschutz", $"Datenschutzauszug ({anfrage.Format}) erstellt", anfrage.Akteur, ct);
        return datei;
    }

    public async Task<Result<Exportdownload>> Handle(DatenexportBefehl anfrage, CancellationToken ct)
    {
        if (!Datenschutzauszug.Formate.Contains(anfrage.Format))
        {
            return Fehler.Validierung("datenschutz.format", "Format muss pdf oder zip sein.");
        }

        var jetzt = zeit.GetUtcNow();
        var mitDateien = anfrage.Dateien && anfrage.Format == "zip";
        var (tabellen, dateien) = await SammelnAsync(new Exportumfang(null, mitDateien), ct);
        var name = $"datenexport-{jetzt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        Exportdownload datei;
        if (anfrage.Format == "zip")
        {
            datei = new(Exportpaket.Zip(tabellen, dateien, Uebersicht("organisation", jetzt, null, tabellen, dateien), standorte: false), "application/zip", name + ".zip");
        }
        else
        {
            var zeilen = tabellen.Select(t => (string?)$"{t.Modul} / {t.Name}: {t.Zeilen.Count} Einträge").ToList();
            var inhalt = new PdfInhalt(
                "Datenexport der Organisation",
                [$"Erstellt: {Zeit(jetzt)}", $"Tabellen: {tabellen.Count}, Einträge: {tabellen.Sum(t => t.Zeilen.Count)}", "Ohne Passwörter, Schlüssel und Zugangstoken."],
                [new PdfAbschnitt("Übersicht", zeilen)]);
            datei = new(pdf.Erstellen(inhalt), "application/pdf", name + ".pdf");
        }

        await VerlaufAsync(Datenschutzauszug.ArtOrganisation, anfrage.Format, mitDateien, anfrage.Akteur, await mitglieder.ImMandantAsync(ct), null, jetzt, ct);
        await log.SchreibenAsync(Logstufe.Info, "datenschutz", $"Datenexport der Organisation ({anfrage.Format}) erstellt", anfrage.Akteur, ct);
        return datei;
    }

    public async Task<Result<IReadOnlyList<DatenschutzauszugDto>>> Handle(DatenschutzverlaufAbfrage anfrage, CancellationToken ct) =>
        (await speicher.DatenschutzverlaufAsync(ct))
        .Select(a => new DatenschutzauszugDto(a.Id, a.Zeit, a.Art, a.Format, a.Dateien, a.ErstelltVon, a.ErstelltVonName, a.Betroffen, a.BetroffenName))
        .ToList();

    private Task<(List<Exporttabelle> Tabellen, List<Exportdatei> Dateien)> SammelnAsync(Exportumfang umfang, CancellationToken ct) =>
        SammelnAsync(module, umfang, ct);

    /// <summary>Daten aller Module für einen Umfang, sortiert nach Modul und Tabelle.</summary>
    internal static async Task<(List<Exporttabelle> Tabellen, List<Exportdatei> Dateien)> SammelnAsync(
        IEnumerable<IDatenexport> module, Exportumfang umfang, CancellationToken ct)
    {
        var tabellen = new List<Exporttabelle>();
        var dateien = new List<Exportdatei>();
        foreach (var m in module)
        {
            var teil = await m.ExportierenAsync(umfang, ct);
            tabellen.AddRange(teil.Tabellen);
            dateien.AddRange(teil.Dateien);
        }

        return (tabellen.OrderBy(t => t.Modul, StringComparer.Ordinal).ThenBy(t => t.Name, StringComparer.Ordinal).ToList(), dateien);
    }

    private async Task VerlaufAsync(
        string art, string format, bool dateien, Guid akteur, IReadOnlyList<MitgliedKurz> personen, MitgliedKurz? betroffen, DateTimeOffset jetzt, CancellationToken ct)
    {
        var ersteller = personen.FirstOrDefault(p => p.KontoId == akteur)?.Name;
        await speicher.DatenschutzauszugHinzufuegenAsync(
            Datenschutzauszug.Neu(art, format, dateien, akteur, ersteller, betroffen?.KontoId, betroffen?.Name, jetzt), ct);
        await speicher.SpeichernAsync(ct);
    }

    private static object Uebersicht(string art, DateTimeOffset jetzt, string? person, List<Exporttabelle> tabellen, List<Exportdatei> dateien) => new
    {
        art,
        erstellt = jetzt,
        person,
        hinweis = "Je Tabelle JSON und CSV (Strichpunkt, UTF-8). Ohne Passwörter, Schlüssel und Zugangstoken.",
        tabellen = tabellen.Select(t => new { modul = t.Modul, name = t.Name, eintraege = t.Zeilen.Count }),
        dateien = dateien.Count,
    };

    /// <summary>Eine Tabelle im PDF des Auszugs: je Eintrag die Spalten mit Wert.</summary>
    private static PdfAbschnitt Abschnitt(Exporttabelle t)
    {
        var zeilen = new List<string?>();
        foreach (var z in t.Zeilen)
        {
            for (var i = 0; i < t.Spalten.Count; i++)
            {
                if (z[i] is not null)
                {
                    var wert = z[i] is DateTimeOffset d ? Zeit(d) : Exportpaket.Text(z[i]);
                    zeilen.Add($"{t.Spalten[i]}: {(wert.Length > PdfWertMax ? wert[..PdfWertMax] + " …" : wert)}");
                }
            }

            zeilen.Add(null);
        }

        return new PdfAbschnitt($"{t.Modul} / {t.Name} ({t.Zeilen.Count})", zeilen);
    }

    private static string Zeit(DateTimeOffset d) => d.ToString("dd.MM.yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture);
}
