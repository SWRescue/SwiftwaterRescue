using Microsoft.EntityFrameworkCore;
using Swiftwater.Dokumente.Application;
using Swiftwater.Dokumente.Domain;

namespace Swiftwater.Dokumente.Infrastructure.Persistenz;

internal sealed class DokumenteSpeicher(DokumenteDbContext db) : IDokumenteSpeicher
{
    /// <summary>Inhalte entfernter Vorschläge, beim Speichern gelöscht.</summary>
    private readonly List<Guid> _inhalteWeg = [];

    public async Task<IReadOnlyList<Ordner>> OrdnerAsync(CancellationToken ct)
    {
        await db.Ordner.LoadAsync(ct);
        return [.. db.Ordner.Local];
    }

    public async Task<IReadOnlyList<Dokument>> DokumenteAsync(CancellationToken ct)
    {
        await db.Dokumente.LoadAsync(ct);
        return [.. db.Dokumente.Local];
    }

    public async Task<Dokument?> DokumentAsync(Guid id, CancellationToken ct) =>
        db.Dokumente.Local.FirstOrDefault(x => x.Id == id) ?? await db.Dokumente.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<Dateiversion>> VersionenAsync(Guid? dokumentId, CancellationToken ct)
    {
        if (dokumentId is { } d)
        {
            await db.Versionen.Where(x => x.DokumentId == d).LoadAsync(ct);
            return [.. db.Versionen.Local.Where(x => x.DokumentId == d)];
        }

        await db.Versionen.LoadAsync(ct);
        return [.. db.Versionen.Local];
    }

    public async Task<Dateiinhalt?> InhaltAsync(Guid id, CancellationToken ct) =>
        db.Inhalte.Local.FirstOrDefault(x => x.Id == id) ?? await db.Inhalte.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<Dateitext>> TexteSuchenAsync(IReadOnlyCollection<Guid> versionen, string begriff, CancellationToken ct)
    {
        if (versionen.Count == 0)
        {
            return [];
        }

        var muster = "%" + begriff.Replace("[", "[[]", StringComparison.Ordinal).Replace("%", "[%]", StringComparison.Ordinal)
            .Replace("_", "[_]", StringComparison.Ordinal) + "%";
        var liste = versionen.ToList();
        var texte = await db.Texte.AsNoTracking().Where(x => liste.Contains(x.Id) && EF.Functions.Like(x.Text, muster)).ToListAsync(ct);

        // Sicherheitsnetz für Datenbanken ohne «[…]»-Maskierung oder mit anderer Sortierfolge
        return [.. texte.Where(x => x.Text.Contains(begriff, StringComparison.OrdinalIgnoreCase))];
    }

    public async Task<long> BelegtAsync(CancellationToken ct)
    {
        var versionen = await db.Versionen.SumAsync(x => (long?)x.Groesse, ct) ?? 0;
        var vorschlaege = await db.Vorschlaege.SumAsync(x => x.Groesse, ct) ?? 0;
        var neu = db.Versionen.Local.Where(x => db.Entry(x).State == EntityState.Added).Sum(x => x.Groesse);
        return versionen + vorschlaege + neu;
    }

    public async Task<IReadOnlyList<Lesebestaetigung>> BestaetigungenAsync(Guid? dokumentId, Guid? kontoId, CancellationToken ct)
    {
        var q = db.Lesebestaetigungen.AsQueryable();
        if (dokumentId is { } d)
        {
            q = q.Where(x => x.DokumentId == d);
        }

        if (kontoId is { } k)
        {
            q = q.Where(x => x.KontoId == k);
        }

        await q.LoadAsync(ct);
        return [.. db.Lesebestaetigungen.Local.Where(x => (dokumentId is null || x.DokumentId == dokumentId) && (kontoId is null || x.KontoId == kontoId))];
    }

    public async Task<IReadOnlyList<Merkeintrag>> MerkeintraegeAsync(Guid kontoId, CancellationToken ct)
    {
        await db.Merkeintraege.Where(x => x.KontoId == kontoId).LoadAsync(ct);
        return [.. db.Merkeintraege.Local.Where(x => x.KontoId == kontoId)];
    }

    public async Task<IReadOnlyList<Vorschlag>> VorschlaegeAsync(Guid? kontoId, bool nurOffen, CancellationToken ct)
    {
        var q = db.Vorschlaege.AsQueryable();
        if (kontoId is { } k)
        {
            q = q.Where(x => x.KontoId == k);
        }

        if (nurOffen)
        {
            q = q.Where(x => x.Stand == Vorschlag.Offen);
        }

        await q.LoadAsync(ct);
        return [.. db.Vorschlaege.Local.Where(x => (kontoId is null || x.KontoId == kontoId) && (!nurOffen || x.Stand == Vorschlag.Offen))];
    }

    public async Task<Vorschlag?> VorschlagAsync(Guid id, CancellationToken ct) =>
        db.Vorschlaege.Local.FirstOrDefault(x => x.Id == id) ?? await db.Vorschlaege.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<Externfreigabe>> FreigabenAsync(Guid einsatzId, CancellationToken ct)
    {
        await db.Freigaben.Where(x => x.EinsatzId == einsatzId).LoadAsync(ct);
        return [.. db.Freigaben.Local.Where(x => x.EinsatzId == einsatzId)];
    }

    public async Task<Externfreigabe?> FreigabeAsync(string tokenHash, CancellationToken ct) =>
        db.Freigaben.Local.FirstOrDefault(x => x.TokenHash == tokenHash) ?? await db.Freigaben.FirstOrDefaultAsync(x => x.TokenHash == tokenHash, ct);

    public async Task<Ablageeinstellungen> AblageeinstellungenAsync(CancellationToken ct)
    {
        var e = db.Ablageeinstellungen.Local.FirstOrDefault() ?? await db.Ablageeinstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Ablageeinstellungen.Neu();
            db.Ablageeinstellungen.Add(e);
        }

        return e;
    }

    public async Task<Fotoeinstellungen> FotoeinstellungenAsync(CancellationToken ct)
    {
        var e = db.Fotoeinstellungen.Local.FirstOrDefault() ?? await db.Fotoeinstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Fotoeinstellungen.Neu();
            db.Fotoeinstellungen.Add(e);
        }

        return e;
    }

    public async Task<IReadOnlyList<Foto>> FotosAsync(Guid einsatzId, CancellationToken ct)
    {
        await db.Fotos.Where(x => x.EinsatzId == einsatzId).LoadAsync(ct);
        return [.. db.Fotos.Local.Where(x => x.EinsatzId == einsatzId)];
    }

    public async Task<Foto?> FotoAsync(Guid id, CancellationToken ct) =>
        db.Fotos.Local.FirstOrDefault(x => x.Id == id) ?? await db.Fotos.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<Fotodaten?> FotodatenAsync(Guid id, CancellationToken ct) =>
        db.Fotodaten.Local.FirstOrDefault(x => x.Id == id) ?? await db.Fotodaten.FirstOrDefaultAsync(x => x.Id == id, ct);

    public void Hinzufuegen<T>(T eintrag)
        where T : class => db.Add(eintrag);

    public void Entfernen<T>(T eintrag)
        where T : class
    {
        if (eintrag is Vorschlag v && v.Dateiname is not null)
        {
            _inhalteWeg.Add(v.Id);
        }

        db.Remove(eintrag);
    }

    public async Task VersionenLoeschenAsync(IReadOnlyCollection<Guid> versionen, CancellationToken ct)
    {
        var ids = versionen.ToList();
        Loesen(db.Versionen.Local.Where(x => ids.Contains(x.Id)));
        Loesen(db.Texte.Local.Where(x => ids.Contains(x.Id)));
        Loesen(db.Inhalte.Local.Where(x => ids.Contains(x.Id)));
        await db.Texte.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(ct);
        await db.Inhalte.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(ct);
        await db.Versionen.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(ct);
    }

    public async Task DokumentLoeschenAsync(Guid id, CancellationToken ct)
    {
        var versionen = await db.Versionen.Where(x => x.DokumentId == id).Select(x => x.Id).ToListAsync(ct);
        await VersionenLoeschenAsync(versionen, ct);
        Loesen(db.Lesebestaetigungen.Local.Where(x => x.DokumentId == id));
        Loesen(db.Merkeintraege.Local.Where(x => x.DokumentId == id));
        Loesen(db.Freigaben.Local.Where(x => x.DokumentId == id));
        Loesen(db.Dokumente.Local.Where(x => x.Id == id));
        await db.Lesebestaetigungen.Where(x => x.DokumentId == id).ExecuteDeleteAsync(ct);
        await db.Merkeintraege.Where(x => x.DokumentId == id).ExecuteDeleteAsync(ct);
        await db.Freigaben.Where(x => x.DokumentId == id).ExecuteDeleteAsync(ct);
        await db.Dokumente.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
    }

    public async Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct)
    {
        var vorschlaege = await db.Vorschlaege.Where(x => x.KontoId == kontoId).Select(x => x.Id).ToListAsync(ct);
        await db.Inhalte.Where(x => vorschlaege.Contains(x.Id)).ExecuteDeleteAsync(ct);
        await db.Vorschlaege.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
        await db.Lesebestaetigungen.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
        await db.Merkeintraege.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
    }

    public async Task SpeichernAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        if (_inhalteWeg.Count > 0)
        {
            var ids = _inhalteWeg.ToList();
            _inhalteWeg.Clear();
            Loesen(db.Inhalte.Local.Where(x => ids.Contains(x.Id)));
            await db.Inhalte.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(ct);
        }
    }

    private void Loesen<T>(IEnumerable<T> eintraege)
        where T : class
    {
        foreach (var e in eintraege.ToList())
        {
            db.Entry(e).State = EntityState.Detached;
        }
    }
}
