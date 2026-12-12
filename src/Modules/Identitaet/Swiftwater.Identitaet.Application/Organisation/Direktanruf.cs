using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Organisation;

/// <summary>Direktanruf (EK-10): Einstellung der Organisation und Telefonnummern je Mitgliedschaft.</summary>
public sealed record DirektanrufAbfrage;

public sealed record DirektanrufSpeichernBefehl(DirektanrufDto Daten);

public sealed record MeinTelefonAbfrage(KontoId KontoId);

public sealed record MeinTelefonSetzenBefehl(KontoId KontoId, TelefonAnfrage Daten);

public sealed record MitgliedTelefonSetzenBefehl(KontoId Akteur, KontoId KontoId, TelefonAnfrage Daten);

public sealed class DirektanrufHandler(IKatalogSpeicher katalog, IMandantKontext mandant, IApplikationslog log) :
    IHandler<DirektanrufAbfrage, DirektanrufDto>,
    IHandler<DirektanrufSpeichernBefehl, DirektanrufDto>,
    IHandler<MeinTelefonAbfrage, TelefonDto>,
    IHandler<MeinTelefonSetzenBefehl, TelefonDto>,
    IHandler<MitgliedTelefonSetzenBefehl, TelefonDto>,
    IDirektanruf
{
    private static readonly Fehler KeinMitglied = Fehler.NichtGefunden("mitglied.nicht_gefunden", "Person nicht gefunden.");

    public async Task<Result<DirektanrufDto>> Handle(DirektanrufAbfrage anfrage, CancellationToken ct) => await RegelAsync(ct);

    public async Task<Result<DirektanrufDto>> Handle(DirektanrufSpeichernBefehl anfrage, CancellationToken ct)
    {
        var r = await katalog.RichtlinieAsync(mandant.MandantId, ct);
        if (r is null)
        {
            r = MandantRichtlinie.Standard(mandant.MandantId);
            katalog.Hinzufuegen(r);
        }

        var d = anfrage.Daten;
        r.DirektanrufSetzen(d.Anzeigen, d.Anrufen, d.Selbst, d.NurLeitung);
        await katalog.SpeichernAsync(ct);
        return AlsDto(r);
    }

    public async Task<Result<TelefonDto>> Handle(MeinTelefonAbfrage anfrage, CancellationToken ct)
    {
        var m = await katalog.MitgliedschaftAsync(anfrage.KontoId, mandant.MandantId, ct);
        return m is null ? KeinMitglied : new TelefonDto(m.Telefon, (await RegelAsync(ct)).Selbst);
    }

    public async Task<Result<TelefonDto>> Handle(MeinTelefonSetzenBefehl anfrage, CancellationToken ct)
    {
        var regel = await RegelAsync(ct);
        if (!regel.Selbst)
        {
            return Fehler.Verboten("telefon.nur_verwaltung", "Die Telefonnummer pflegt die Verwaltung.");
        }

        return await SetzenAsync(anfrage.KontoId, anfrage.Daten, regel.Selbst, ct);
    }

    public async Task<Result<TelefonDto>> Handle(MitgliedTelefonSetzenBefehl anfrage, CancellationToken ct)
    {
        var r = await SetzenAsync(anfrage.KontoId, anfrage.Daten, (await RegelAsync(ct)).Selbst, ct);
        if (r.IstErfolg)
        {
            await log.SchreibenAsync(Logstufe.Info, "benutzer", "Telefonnummer einer Person geändert", anfrage.Akteur.Wert, ct);
        }

        return r;
    }

    private async Task<Result<TelefonDto>> SetzenAsync(KontoId kontoId, TelefonAnfrage daten, bool selbst, CancellationToken ct)
    {
        var m = await katalog.MitgliedschaftAsync(kontoId, mandant.MandantId, ct);
        if (m is null)
        {
            return KeinMitglied;
        }

        var r = m.TelefonSetzen(daten.Telefon);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await katalog.SpeichernAsync(ct);
        return new TelefonDto(m.Telefon, selbst);
    }

    public async Task<DirektanrufDto> RegelAsync(CancellationToken ct) =>
        AlsDto(await katalog.RichtlinieAsync(mandant.MandantId, ct) ?? MandantRichtlinie.Standard(mandant.MandantId));

    public async Task<IReadOnlyDictionary<Guid, string>> NummernAsync(CancellationToken ct) =>
        (await katalog.MitgliedschaftenImMandantAsync(mandant.MandantId, ct))
            .Where(m => m.Telefon is not null)
            .ToDictionary(m => m.KontoId.Wert, m => m.Telefon!);

    private static DirektanrufDto AlsDto(MandantRichtlinie r) => new(r.TelefonAnzeigen, r.TelefonAnrufen, r.TelefonSelbst, r.TelefonNurLeitung);
}
