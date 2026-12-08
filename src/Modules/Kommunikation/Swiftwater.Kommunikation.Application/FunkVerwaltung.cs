using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Kommunikation.Contracts;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Application;

public sealed record FunkVerwaltungAbfrage;

public sealed record FunkeinstellungenBefehl(FunkeinstellungenAnfrage Daten);

public sealed record KanalAnlegenBefehl(KanalAnfrage Daten);

public sealed record KanalAendernBefehl(Guid Id, KanalAnfrage Daten);

public sealed record KanalReihenfolgeBefehl(IReadOnlyList<Guid> Ids);

public sealed record FunkTypBefehl(Guid EinsatztypId, FunkTypDto Daten);

public sealed record MedientestBefehl;

public sealed record TranskriptionstestBefehl;

/// <summary>Verwaltung des Funks: Einstellungen, Kanäle, Funk je Einsatztyp und Verbindungstests (FK-11, FK-17). Rechte prüfen die Endpunkte.</summary>
public sealed class FunkVerwaltung(
    IKommunikationSpeicher speicher,
    IEinsatzkonfiguration konfiguration,
    IGeheimnisschutz schutz,
    ILivekitServer livekit,
    ITranskription transkription) :
    IHandler<FunkVerwaltungAbfrage, FunkVerwaltungDto>,
    IHandler<FunkeinstellungenBefehl, Erledigt>,
    IHandler<KanalAnlegenBefehl, KanalDto>,
    IHandler<KanalAendernBefehl, Erledigt>,
    IHandler<KanalReihenfolgeBefehl, Erledigt>,
    IHandler<FunkTypBefehl, Erledigt>,
    IHandler<MedientestBefehl, VerbindungstestDto>,
    IHandler<TranskriptionstestBefehl, VerbindungstestDto>
{
    private static readonly Fehler KanalFehlt = Fehler.NichtGefunden("funk.kanal_nicht_gefunden", "Diesen Kanal gibt es nicht.");

    public async Task<Result<FunkVerwaltungDto>> Handle(FunkVerwaltungAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.FunkeinstellungenAsync(ct);
        var kanaele = await Funkregeln.KanaeleAsync(speicher, konfiguration, ct);
        var typen = await speicher.FunkTypenAsync(ct);
        var k = await konfiguration.KonfigurationAsync(ct);
        return new FunkVerwaltungDto(
            new FunkeinstellungenDto(
                e.DurchsagenAn, e.MaxSekunden, e.Mithoeren, e.SprechenOhneRolle, e.MedienUrl, e.MedienSchluessel, !string.IsNullOrEmpty(e.MedienGeheimnis),
                e.TranskriptionUrl, e.TranskriptionModell, !string.IsNullOrEmpty(e.TranskriptionSchluessel)),
            [.. kanaele.Select(Dto)],
            [.. k.Einsatztypen.OrderBy(t => t.Reihenfolge).Select(t => Dto(typen.FirstOrDefault(x => x.EinsatztypId == t.Id) ?? FunkTyp.Neu(t.Id)))]);
    }

    public async Task<Result<Erledigt>> Handle(FunkeinstellungenBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var e = await speicher.FunkeinstellungenAsync(ct);
        var r = e.Aendern(d.DurchsagenAn, d.MaxSekunden, d.Mithoeren, d.SprechenOhneRolle);
        if (r.IstErfolg)
        {
            r = e.Medienserver(d.MedienUrl, d.MedienSchluessel, string.IsNullOrWhiteSpace(d.MedienGeheimnis) ? null : schutz.Schuetzen(d.MedienGeheimnis.Trim()));
        }

        if (r.IstErfolg)
        {
            var schluessel = d.TranskriptionSchluessel?.Trim() switch
            {
                null or "" => null,
                "-" => string.Empty,
                { } s => schutz.Schuetzen(s),
            };
            r = e.Transkription(d.TranskriptionUrl, d.TranskriptionModell, schluessel);
        }

        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<KanalDto>> Handle(KanalAnlegenBefehl anfrage, CancellationToken ct)
    {
        var kanaele = await Funkregeln.KanaeleAsync(speicher, konfiguration, ct);
        var neu = Kanal.Neu(anfrage.Daten.Name, Gruppe(anfrage.Daten.Hoeren), Gruppe(anfrage.Daten.Sprechen), kanaele.Count == 0 ? 0 : kanaele.Max(k => k.Reihenfolge) + 1);
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        if (!anfrage.Daten.Aktiv)
        {
            neu.Wert.Aendern(neu.Wert.Name, neu.Wert.Hoeren, neu.Wert.Sprechen, false);
        }

        speicher.Hinzufuegen(neu.Wert);
        await speicher.SpeichernAsync(ct);
        return Dto(neu.Wert);
    }

    public async Task<Result<Erledigt>> Handle(KanalAendernBefehl anfrage, CancellationToken ct)
    {
        var kanal = (await speicher.KanaeleAsync(ct)).FirstOrDefault(k => k.Id == anfrage.Id);
        if (kanal is null)
        {
            return KanalFehlt;
        }

        var r = kanal.Aendern(anfrage.Daten.Name, Gruppe(anfrage.Daten.Hoeren), Gruppe(anfrage.Daten.Sprechen), anfrage.Daten.Aktiv);
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(KanalReihenfolgeBefehl anfrage, CancellationToken ct)
    {
        var kanaele = await speicher.KanaeleAsync(ct);
        var i = 0;
        foreach (var id in anfrage.Ids ?? [])
        {
            if (kanaele.FirstOrDefault(k => k.Id == id) is { } k)
            {
                k.Einreihen(i++);
            }
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(FunkTypBefehl anfrage, CancellationToken ct)
    {
        if (await konfiguration.EinsatztypAsync(anfrage.EinsatztypId, ct) is null)
        {
            return Fehler.NichtGefunden("einsatz.typ_unbekannt", "Diesen Einsatztyp gibt es nicht.");
        }

        var d = anfrage.Daten;
        var typ = (await speicher.FunkTypenAsync(ct)).FirstOrDefault(t => t.EinsatztypId == anfrage.EinsatztypId);
        if (typ is null)
        {
            typ = FunkTyp.Neu(anfrage.EinsatztypId);
            speicher.Hinzufuegen(typ);
        }

        var kanaele = await speicher.KanaeleAsync(ct);
        var r = typ.Aendern(d.Konferenz, d.Durchsagen, d.Transkription, d.Externe, (d.Kanaele ?? []).Where(id => kanaele.Any(k => k.Id == id)), d.Aufbewahrung, d.Stufe);
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<VerbindungstestDto>> Handle(MedientestBefehl anfrage, CancellationToken ct)
    {
        var e = await speicher.FunkeinstellungenAsync(ct);
        if (Funkregeln.Medien(e, schutz) is not { } m)
        {
            return new VerbindungstestDto(false, "funk.medien_fehlt");
        }

        var fehler = await livekit.PruefenAsync(m, ct);
        return new VerbindungstestDto(fehler is null, fehler);
    }

    public async Task<Result<VerbindungstestDto>> Handle(TranskriptionstestBefehl anfrage, CancellationToken ct)
    {
        var e = await speicher.FunkeinstellungenAsync(ct);
        if (Funkregeln.Transkription(e, schutz) is not { } t)
        {
            return new VerbindungstestDto(false, "funk.transkription_fehlt");
        }

        var text = await transkription.TranskribierenAsync(t, Stille(), "audio/wav", ct);
        return new VerbindungstestDto(text is not null, text is null ? "funk.transkription_fehler" : null);
    }

    /// <summary>Eine halbe Sekunde Stille als WAV (16 kHz, mono, 16 Bit) für den Verbindungstest.</summary>
    internal static byte[] Stille()
    {
        const int rate = 16000;
        const int daten = rate; // 0,5 s × 2 Byte
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8);
        w.Write(36 + daten);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(rate);
        w.Write(rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(daten);
        w.Write(new byte[daten]);
        w.Flush();
        return ms.ToArray();
    }

    private static Zielgruppe Gruppe(ZielgruppeDto? g) =>
        g is null ? new Zielgruppe(false, false, [], []) : new Zielgruppe(g.Alle, g.Leitung, g.Rollen ?? [], g.Optionen ?? []);

    private static ZielgruppeDto Dto(Zielgruppe g) => new(g.Alle, g.Leitung, g.Rollen, g.Optionen);

    private static KanalDto Dto(Kanal k) => new(k.Id, k.Name, k.Reihenfolge, k.Aktiv, Dto(k.Hoeren), Dto(k.Sprechen));

    private static FunkTypDto Dto(FunkTyp t) => new(t.EinsatztypId, t.Konferenz, t.Durchsagen, t.Transkription, t.Externe, t.Kanaele, t.Aufbewahrung, t.Stufe);
}
