using Microsoft.EntityFrameworkCore;
using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Domain.Einmaltokens;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.Identitaet.Domain.Sitzungen;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Infrastructure.Persistenz;

internal sealed class KatalogSpeicher(IdentitaetDbContext db) : IKatalogSpeicher
{
    public Task<Konto?> KontoAsync(KontoId id, CancellationToken ct) =>
        db.Konten.FirstOrDefaultAsync(k => k.Id == id, ct);

    public async Task<IReadOnlyList<Konto>> KontenAsync(IReadOnlyCollection<KontoId> ids, CancellationToken ct) =>
        await db.Konten.Where(k => ids.Contains(k.Id)).ToListAsync(ct);

    public async Task<Konto?> KontoNachAnmeldenameOderEmailAsync(string eingabe, CancellationToken ct)
    {
        var wert = Konto.Normalisieren(eingabe);
        return await db.Konten.FirstOrDefaultAsync(k => k.NormalisierterAnmeldename == wert, ct)
            ?? await db.Konten.FirstOrDefaultAsync(k => k.NormalisierteEmail == wert, ct);
    }

    public Task<bool> AnmeldenameVergebenAsync(string anmeldename, CancellationToken ct)
    {
        var wert = Konto.Normalisieren(anmeldename);
        return db.Konten.AnyAsync(k => k.NormalisierterAnmeldename == wert, ct);
    }

    public Task<bool> EmailVergebenAsync(string email, CancellationToken ct)
    {
        var wert = Konto.Normalisieren(email);
        return db.Konten.AnyAsync(k => k.NormalisierteEmail == wert, ct);
    }

    public Task<bool> PlattformAdministratorVorhandenAsync(CancellationToken ct) =>
        db.Konten.AnyAsync(k => k.IstPlattformAdministrator && k.Aktiv, ct);

    public void Hinzufuegen(Konto konto) => db.Konten.Add(konto);

    public Task<Sitzung?> SitzungAsync(Guid id, CancellationToken ct) =>
        db.Sitzungen.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<Sitzung?> SitzungNachTokenAsync(byte[] hash, CancellationToken ct) =>
        db.Sitzungen.FirstOrDefaultAsync(s => s.TokenHash == hash || s.VorherigerTokenHash == hash, ct);

    public async Task<IReadOnlyList<Sitzung>> OffeneSitzungenAsync(KontoId kontoId, CancellationToken ct) =>
        await db.Sitzungen.Where(s => s.KontoId == kontoId && s.BeendetAm == null).ToListAsync(ct);

    public async Task<IReadOnlyList<Sitzung>> OffeneSitzungenAsync(IReadOnlyCollection<KontoId> konten, CancellationToken ct) =>
        await db.Sitzungen.Where(s => konten.Contains(s.KontoId) && s.BeendetAm == null).ToListAsync(ct);

    public void Hinzufuegen(Sitzung sitzung) => db.Sitzungen.Add(sitzung);

    public async Task<IReadOnlyList<Mitgliedschaft>> MitgliedschaftenAsync(KontoId kontoId, CancellationToken ct) =>
        await db.Mitgliedschaften.Where(m => m.KontoId == kontoId).ToListAsync(ct);

    public async Task<IReadOnlyList<Mitgliedschaft>> MitgliedschaftenImMandantAsync(MandantId mandantId, CancellationToken ct) =>
        await db.Mitgliedschaften.Where(m => m.MandantId == mandantId).ToListAsync(ct);

    public Task<Mitgliedschaft?> MitgliedschaftAsync(KontoId kontoId, MandantId mandantId, CancellationToken ct) =>
        db.Mitgliedschaften.FirstOrDefaultAsync(m => m.KontoId == kontoId && m.MandantId == mandantId, ct);

    public void Hinzufuegen(Mitgliedschaft mitgliedschaft) => db.Mitgliedschaften.Add(mitgliedschaft);

    public void Entfernen(Mitgliedschaft mitgliedschaft) => db.Mitgliedschaften.Remove(mitgliedschaft);

    public Task<MandantRichtlinie?> RichtlinieAsync(MandantId mandantId, CancellationToken ct) =>
        db.Richtlinien.FirstOrDefaultAsync(r => r.Id == mandantId, ct);

    public async Task<IReadOnlyList<MandantRichtlinie>> RichtlinienAsync(IReadOnlyCollection<MandantId> mandanten, CancellationToken ct) =>
        await db.Richtlinien.Where(r => mandanten.Contains(r.Id)).ToListAsync(ct);

    public void Hinzufuegen(MandantRichtlinie richtlinie) => db.Richtlinien.Add(richtlinie);

    public Task<Einmaltoken?> EinmaltokenAsync(byte[] hash, CancellationToken ct) =>
        db.Einmaltokens.FirstOrDefaultAsync(t => t.Hash == hash, ct);

    public Task<Einmaltoken?> NeuestesEinmaltokenAsync(KontoId kontoId, EinmaltokenZweck zweck, CancellationToken ct) =>
        db.Einmaltokens.Where(t => t.KontoId == kontoId && t.Zweck == zweck).OrderByDescending(t => t.ErstelltAm).FirstOrDefaultAsync(ct);

    public void Hinzufuegen(Einmaltoken token) => db.Einmaltokens.Add(token);

    public void Entfernen(Konto konto) => db.Konten.Remove(konto);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
