using Swiftwater.Dokumente.Contracts;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Application;

public sealed record FotosAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record FotoSendenBefehl(Guid Akteur, Guid EinsatzId, FotoAnfrage Daten);

public sealed record FotoBildAbfrage(Guid Akteur, Guid EinsatzId, Guid Id, bool Vorschau);

public sealed record FotoAendernBefehl(Guid Akteur, Guid EinsatzId, Guid Id, string? Bemerkung);

public sealed record FotoLoeschenBefehl(Guid Akteur, Guid EinsatzId, Guid Id);

public sealed record FotoeinstellungenAbfrage;

public sealed record FotoeinstellungenBefehl(FotoeinstellungenDto Daten);

/// <summary>
/// Fotos mit Standort im Einsatz (FO-01 bis FO-08): sichtbar für aktive Teilnehmende und die Einsatzleitung,
/// nach dem Einsatz für Personen mit Zugriff auf den Einsatz; nie öffentlich, Bilder nur über die API.
/// </summary>
public sealed class Fotos(IDokumenteSpeicher speicher, IEinsatzZugriff einsaetze, IMitgliederAbfrage namen, TimeProvider zeit) :
    IHandler<FotosAbfrage, FotosDto>,
    IHandler<FotoSendenBefehl, FotoDto>,
    IHandler<FotoBildAbfrage, Datei>,
    IHandler<FotoAendernBefehl, FotoDto>,
    IHandler<FotoLoeschenBefehl, Erledigt>,
    IHandler<FotoeinstellungenAbfrage, FotoeinstellungenDto>,
    IHandler<FotoeinstellungenBefehl, Erledigt>
{
    public const string Funktion = "photos";
    private static readonly Fehler Fehlt = Fehler.NichtGefunden("fotos.nicht_gefunden", "Dieses Foto gibt es nicht.");
    private static readonly Fehler KeinZugriff = Fehler.Verboten("fotos.kein_zugriff", "Die Fotos sehen aktive Teilnehmende und die Einsatzleitung.");

    public async Task<Result<FotosDto>> Handle(FotosAbfrage anfrage, CancellationToken ct)
    {
        var e = await SehenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        var fotos = await speicher.FotosAsync(anfrage.EinsatzId, ct);
        var n = await namen.NamenAsync(ct);
        var w = (await speicher.FotoeinstellungenAsync(ct)).Werte;
        return new FotosDto(
            [.. fotos.OrderByDescending(f => f.Aufnahme).Select(f => Dto(f, n, anfrage.Akteur, e.Wert.Leitung))],
            new FotoeinstellungenDto(w.SpeicherMb, w.Kante, w.Qualitaet),
            fotos.Sum(f => f.Groesse));
    }

    public async Task<Result<FotoDto>> Handle(FotoSendenBefehl anfrage, CancellationToken ct)
    {
        var e = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        if (!e.Wert.FunktionAn(Funktion))
        {
            return Fehler.Verboten("fotos.funktion_aus", "Fotos sind bei diesem Einsatztyp ausgeschaltet.");
        }

        if (!e.Wert.Laeuft)
        {
            return Fehler.Konflikt("fotos.einsatz_beendet", "Der Einsatz ist beendet; das Foto wird nicht mehr angenommen.");
        }

        if (!e.Wert.Teilnehmend && !e.Wert.Leitung)
        {
            return KeinZugriff;
        }

        var a = anfrage.Daten;
        var bild = Base64(a.Bild);
        var vorschau = string.IsNullOrEmpty(a.Vorschau) ? bild : Base64(a.Vorschau);
        var b = bild is null ? null : Jpeg.Bereinigen(bild);
        var v = vorschau is null ? null : Jpeg.Bereinigen(vorschau);
        if (b is null || v is null)
        {
            return Fehler.Validierung("fotos.kein_jpeg", "Das Foto muss ein JPEG sein.");
        }

        var w = (await speicher.FotoeinstellungenAsync(ct)).Werte;
        var groesse = (long)b.Length + v.Length;
        if ((await speicher.FotosAsync(anfrage.EinsatzId, ct)).Sum(f => f.Groesse) + groesse > w.SpeicherMb * 1024L * 1024L)
        {
            return Fehler.Konflikt("fotos.speicher_voll", "Der Speicher für Fotos dieses Einsatzes ist voll.");
        }

        var foto = Foto.Neu(anfrage.EinsatzId, anfrage.Akteur, a.Aufnahme, a.Breite, a.Laenge, a.Genauigkeit, a.Richtung, a.Bemerkung, groesse, zeit.GetUtcNow());
        if (!foto.IstErfolg)
        {
            return foto.Fehler;
        }

        speicher.Hinzufuegen(foto.Wert);
        speicher.Hinzufuegen(Fotodaten.Neu(foto.Wert.Id, b, v));
        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, "foto", null, ct);
        await einsaetze.GeaendertAsync(anfrage.EinsatzId, ct);
        return Dto(foto.Wert, await namen.NamenAsync(ct), anfrage.Akteur, e.Wert.Leitung);
    }

    public async Task<Result<Datei>> Handle(FotoBildAbfrage anfrage, CancellationToken ct)
    {
        var e = await SehenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        if (await speicher.FotoAsync(anfrage.Id, ct) is not { } f || f.EinsatzId != anfrage.EinsatzId || await speicher.FotodatenAsync(f.Id, ct) is not { } d)
        {
            return Fehlt;
        }

        return new Datei(anfrage.Vorschau ? d.Vorschau : d.Bild, "image/jpeg", $"foto-{f.Aufnahme:yyyyMMdd-HHmmss}.jpg", true);
    }

    public async Task<Result<FotoDto>> Handle(FotoAendernBefehl anfrage, CancellationToken ct)
    {
        var (f, leitung, fehler) = await AenderbarAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Id, ct);
        if (fehler is not null)
        {
            return fehler;
        }

        var r = f!.BemerkungAendern(anfrage.Bemerkung);
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        await einsaetze.GeaendertAsync(anfrage.EinsatzId, ct);
        return Dto(f, await namen.NamenAsync(ct), anfrage.Akteur, leitung);
    }

    public async Task<Result<Erledigt>> Handle(FotoLoeschenBefehl anfrage, CancellationToken ct)
    {
        var (f, _, fehler) = await AenderbarAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Id, ct);
        if (fehler is not null)
        {
            return fehler;
        }

        if (await speicher.FotodatenAsync(f!.Id, ct) is { } d)
        {
            speicher.Entfernen(d);
        }

        speicher.Entfernen(f);
        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, "foto_geloescht", null, ct);
        await einsaetze.GeaendertAsync(anfrage.EinsatzId, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<FotoeinstellungenDto>> Handle(FotoeinstellungenAbfrage anfrage, CancellationToken ct)
    {
        var w = (await speicher.FotoeinstellungenAsync(ct)).Werte;
        return new FotoeinstellungenDto(w.SpeicherMb, w.Kante, w.Qualitaet);
    }

    public async Task<Result<Erledigt>> Handle(FotoeinstellungenBefehl anfrage, CancellationToken ct)
    {
        var e = await speicher.FotoeinstellungenAsync(ct);
        var r = e.Aendern(new Fotowerte(anfrage.Daten.SpeicherMb, anfrage.Daten.Kante, anfrage.Daten.Qualitaet));
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    /// <summary>Laufend: aktive Teilnehmende und Einsatzleitung; beendet: wer den Einsatz sieht (FO-06).</summary>
    private async Task<Result<EinsatzZugriffDto>> SehenAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var e = await einsaetze.LadenAsync(akteur, einsatzId, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        if (!e.Wert.FunktionAn(Funktion))
        {
            return Fehler.Verboten("fotos.funktion_aus", "Fotos sind bei diesem Einsatztyp ausgeschaltet.");
        }

        return e.Wert.Laeuft && !e.Wert.Teilnehmend && !e.Wert.Leitung ? KeinZugriff : e.Wert;
    }

    /// <summary>Ändern und löschen dürfen die aufnehmende Person und die Einsatzleitung (FO-05).</summary>
    private async Task<(Foto? Foto, bool Leitung, Fehler? Fehler)> AenderbarAsync(Guid akteur, Guid einsatzId, Guid id, CancellationToken ct)
    {
        var e = await SehenAsync(akteur, einsatzId, ct);
        if (!e.IstErfolg)
        {
            return (null, false, e.Fehler);
        }

        if (await speicher.FotoAsync(id, ct) is not { } f || f.EinsatzId != einsatzId)
        {
            return (null, false, Fehlt);
        }

        return f.KontoId == akteur || e.Wert.Leitung
            ? (f, e.Wert.Leitung, null)
            : (null, false, Fehler.Verboten("fotos.nicht_eigenes", "Nur die aufnehmende Person und die Einsatzleitung ändern ein Foto."));
    }

    private static byte[]? Base64(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var i = text.IndexOf(',', StringComparison.Ordinal);
        var roh = text.StartsWith("data:", StringComparison.Ordinal) && i > 0 ? text[(i + 1)..] : text;
        var puffer = new byte[roh.Length * 3 / 4 + 3];
        return Convert.TryFromBase64String(roh, puffer, out var n) ? puffer[..n] : null;
    }

    private static FotoDto Dto(Foto f, IReadOnlyDictionary<Guid, string> namen, Guid akteur, bool leitung) => new(
        f.Id, f.KontoId, namen.GetValueOrDefault(f.KontoId, "?"), f.Aufnahme, f.Breite, f.Laenge, f.Genauigkeit, f.Richtung, f.Bemerkung, f.KontoId == akteur || leitung);
}

/// <summary>Namen der Mitglieder (auch deaktivierte).</summary>
public interface IMitgliederAbfrage
{
    Task<IReadOnlyDictionary<Guid, string>> NamenAsync(CancellationToken ct);
}

internal sealed class MitgliederAbfrage(Identitaet.Contracts.IMitgliederVerzeichnis verzeichnis) : IMitgliederAbfrage
{
    public async Task<IReadOnlyDictionary<Guid, string>> NamenAsync(CancellationToken ct) =>
        (await verzeichnis.ImMandantAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
}
