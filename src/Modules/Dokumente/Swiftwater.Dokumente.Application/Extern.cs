using System.Security.Cryptography;
using System.Text;
using Swiftwater.Dokumente.Contracts;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Application;

public sealed record FreigabenAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record FreigebenBefehl(Guid Akteur, Guid EinsatzId, ExternAnfrage Daten);

public sealed record FreigabeZuruecknehmenBefehl(Guid Akteur, Guid EinsatzId, Guid Id);

public sealed record GastDokumentAbfrage(string Token);

public sealed record GastDateiAbfrage(string Token);

/// <summary>Token der Links für Externe: zufällig, gespeichert wird nur der Hash.</summary>
internal static class Linktoken
{
    public static string Neu() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary>
/// Einträge an Externe ohne Konto (DO-11): die Einsatzleitung gibt frei, gültig bis zur Rücknahme oder zum Einsatzende,
/// mit Grenze je Stunde; nie in der öffentlichen Ansicht.
/// </summary>
public sealed class Externe(
    IDokumenteSpeicher speicher,
    Leserdienst leser,
    IEinsatzZugriff einsaetze,
    ISystemstart system,
    TimeProvider zeit) :
    IHandler<FreigabenAbfrage, IReadOnlyList<ExternDto>>,
    IHandler<FreigebenBefehl, ExternNeuDto>,
    IHandler<FreigabeZuruecknehmenBefehl, Erledigt>,
    IHandler<GastDokumentAbfrage, GastDokumentDto>,
    IHandler<GastDateiAbfrage, Datei>
{
    private static readonly Fehler LinkUngueltig = Fehler.NichtGefunden("dokumente.link_ungueltig", "Dieser Link ist nicht mehr gültig.");

    public async Task<Result<IReadOnlyList<ExternDto>>> Handle(FreigabenAbfrage anfrage, CancellationToken ct)
    {
        var e = await LeitungAsync(anfrage.Akteur, anfrage.EinsatzId, false, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        var dokumente = await speicher.DokumenteAsync(ct);
        return (await speicher.FreigabenAsync(anfrage.EinsatzId, ct)).OrderByDescending(f => f.Erstellt).Select(f => Dto(f, dokumente)).ToList();
    }

    public async Task<Result<ExternNeuDto>> Handle(FreigebenBefehl anfrage, CancellationToken ct)
    {
        var e = await LeitungAsync(anfrage.Akteur, anfrage.EinsatzId, true, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        if (s.Alle.FirstOrDefault(d => d.Id == anfrage.Daten.EintragId) is not { Aktiv: true } d || !s.Sieht(d))
        {
            return AblageLesen.Fehlt;
        }

        var w = (await speicher.AblageeinstellungenAsync(ct)).Werte;
        if (w.NurTeilbare && !s.Baum.Teilbar(d.OrdnerId))
        {
            return Fehler.Verboten("dokumente.nicht_teilbar", "Dieser Ordner ist nicht mit Externen teilbar.");
        }

        var token = Linktoken.Neu();
        var f = Externfreigabe.Neu(anfrage.EinsatzId, d.Id, Linktoken.Hash(token), anfrage.Daten.Herunterladen ?? w.ExternHerunterladen, anfrage.Daten.ProStunde ?? w.ExternProStunde, anfrage.Akteur, zeit.GetUtcNow());
        if (!f.IstErfolg)
        {
            return f.Fehler;
        }

        speicher.Hinzufuegen(f.Wert);
        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, "dok_extern", new Dictionary<string, string> { ["titel"] = d.Titel }, ct);
        return new ExternNeuDto(Dto(f.Wert, s.Alle), token);
    }

    public async Task<Result<Erledigt>> Handle(FreigabeZuruecknehmenBefehl anfrage, CancellationToken ct)
    {
        var e = await LeitungAsync(anfrage.Akteur, anfrage.EinsatzId, false, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        if ((await speicher.FreigabenAsync(anfrage.EinsatzId, ct)).FirstOrDefault(f => f.Id == anfrage.Id) is not { } f)
        {
            return LinkUngueltig;
        }

        if (f.Gueltig)
        {
            f.Zuruecknehmen(zeit.GetUtcNow());
            await speicher.SpeichernAsync(ct);
            await LoggenEndeAsync(f, anfrage.Akteur, ct);
        }

        return Erledigt.Wert;
    }

    public async Task<Result<GastDokumentDto>> Handle(GastDokumentAbfrage anfrage, CancellationToken ct)
    {
        var g = await GastAsync(anfrage.Token, ct);
        if (!g.IstErfolg)
        {
            return g.Fehler;
        }

        var (f, d, v) = g.Wert;
        return new GastDokumentDto(d.Titel, d.Beschreibung, d.Art, d.Inhalt, d.Url, v?.Dateiname, v?.Inhaltstyp, v is not null && Dateipruefung.Anzeigen(v.Inhaltstyp), f.Herunterladen);
    }

    public async Task<Result<Datei>> Handle(GastDateiAbfrage anfrage, CancellationToken ct)
    {
        var g = await GastAsync(anfrage.Token, ct);
        if (!g.IstErfolg)
        {
            return g.Fehler;
        }

        var (f, _, v) = g.Wert;
        if (v is null || await speicher.InhaltAsync(v.Id, ct) is not { } inhalt)
        {
            return LinkUngueltig;
        }

        var anzeigen = Dateipruefung.Anzeigen(v.Inhaltstyp);
        if (!f.Herunterladen && !anzeigen)
        {
            return Fehler.Verboten("dokumente.nur_ansehen", "Diese Datei darf nicht heruntergeladen werden.");
        }

        return new Datei(inhalt.Daten, v.Inhaltstyp, v.Dateiname, anzeigen);
    }

    private async Task<Result<(Externfreigabe Freigabe, Dokument Dokument, Dateiversion? Version)>> GastAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 100)
        {
            return LinkUngueltig;
        }

        var f = await speicher.FreigabeAsync(Linktoken.Hash(token), ct);
        if (f is null || !f.Gueltig || await system.EinsatzAsync(f.EinsatzId, ct) is not { Laeuft: true } einsatz || !einsatz.Funktionen.Contains("docs")
            || await speicher.DokumentAsync(f.DokumentId, ct) is not { Aktiv: true } d)
        {
            return LinkUngueltig;
        }

        if (!f.Abrufen(zeit.GetUtcNow()))
        {
            await speicher.SpeichernAsync(ct);
            return Fehler.Konflikt("dokumente.zu_viele_abrufe", "Zu viele Abrufe; bitte später erneut versuchen.");
        }

        await speicher.SpeichernAsync(ct);
        var v = d.Art == Dokument.Datei ? (await speicher.VersionenAsync(d.Id, ct)).FirstOrDefault(x => x.Nummer == d.Version) : null;
        return (f, d, v);
    }

    private async Task<Result<EinsatzZugriffDto>> LeitungAsync(Guid akteur, Guid einsatzId, bool laufend, CancellationToken ct)
    {
        var e = await einsaetze.LadenAsync(akteur, einsatzId, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        if (!e.Wert.FunktionAn("docs"))
        {
            return Fehler.Verboten("dokumente.funktion_aus", "Die Dokumente sind bei diesem Einsatztyp ausgeschaltet.");
        }

        if (!e.Wert.Leitung || (laufend && !e.Wert.Laeuft))
        {
            return Fehler.Verboten("dokumente.nur_leitung", "Nur die Einsatzleitung eines laufenden Einsatzes gibt Dokumente frei.");
        }

        return e.Wert;
    }

    internal Task LoggenEndeAsync(Externfreigabe f, Guid? akteur, CancellationToken ct) =>
        einsaetze.LoggenAsync(f.EinsatzId, akteur, "dok_extern_ende", new Dictionary<string, string> { ["abrufe"] = f.Abrufe.ToString(System.Globalization.CultureInfo.InvariantCulture) }, ct);

    private static ExternDto Dto(Externfreigabe f, IReadOnlyList<Dokument> dokumente) =>
        new(f.Id, f.DokumentId, dokumente.FirstOrDefault(d => d.Id == f.DokumentId)?.Titel ?? "?", f.Herunterladen, f.ProStunde, f.Abrufe, f.Erstellt, f.Gueltig);
}

/// <summary>Einsatzende: Freigaben an Externe verfallen (DO-11), im Einsatzlog mit der Zahl der Abrufe.</summary>
internal sealed class DokumenteTeilnahmeEnde(IDokumenteSpeicher speicher, Externe externe, TimeProvider zeit) : ITeilnahmeBeendet
{
    public async Task BeendetAsync(Guid einsatzId, Guid? kontoId, CancellationToken ct)
    {
        if (kontoId is not null)
        {
            return;
        }

        var offen = (await speicher.FreigabenAsync(einsatzId, ct)).Where(f => f.Gueltig).ToList();
        foreach (var f in offen)
        {
            f.Zuruecknehmen(zeit.GetUtcNow());
        }

        await speicher.SpeichernAsync(ct);
        foreach (var f in offen)
        {
            await externe.LoggenEndeAsync(f, null, ct);
        }
    }
}

/// <summary>Konto gelöscht: persönliche Daten der Ablage entfernen.</summary>
internal sealed class DokumentePersonEntfernt(IDokumenteSpeicher speicher) : IPersonEntfernt
{
    public Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct) =>
        kontoGeloescht ? speicher.PersonLoeschenAsync(kontoId, ct) : Task.CompletedTask;
}
