using Swiftwater.Checklisten.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Checklisten.Application;

/// <summary>Stand einer periodischen Kontrolle eines Fahrzeugs (CL-07).</summary>
/// <param name="Vorlage">Periodische Checkliste.</param>
/// <param name="Fahrzeug">Fahrzeug passender Art.</param>
/// <param name="Offen">Begonnene, noch nicht erledigte Kontrolle oder leer.</param>
/// <param name="LetzteErledigt">Letztes Erledigen oder leer.</param>
/// <param name="Faellig">Fällig ab; leer = noch nie erledigt (sofort fällig).</param>
public sealed record Fahrzeugkontrolle(Checkliste Vorlage, FahrzeugEintrag Fahrzeug, Checklistenlauf? Offen, DateTimeOffset? LetzteErledigt, DateTimeOffset? Faellig)
{
    public bool IstFaellig(DateTimeOffset jetzt) => Offen is not null || Faellig is null || Faellig <= jetzt;
}

/// <summary>
/// Periodische Fahrzeugkontrollen (CL-03, CL-07): je Fahrzeug passender Art ab dem letzten Erledigen alle n Tage fällig;
/// zuständig sind die gewählten Einsatzgruppen, ohne Wahl alle mit dem Recht «Checklisten und Mängel verwalten».
/// </summary>
public sealed class Fahrzeugkontrollen(
    IChecklistenSpeicher speicher,
    IFahrzeugVerzeichnis fahrzeuge,
    IBerechtigungen berechtigungen,
    IGruppenVerzeichnis gruppen)
{
    /// <summary>Ist die Person für die periodische Liste zuständig?</summary>
    public async Task<bool> ZustaendigAsync(Checkliste vorlage, Guid akteur, CancellationToken ct)
    {
        if (vorlage.Gruppen.Count == 0)
        {
            return (await berechtigungen.ImMandantAsync(akteur, ct)).Hat(Rechte.ChecklistenVerwalten);
        }

        return (await gruppen.GruppenAsync(ct)).Any(g => g.Aktiv && vorlage.Gruppen.Contains(g.Id) && g.Mitglieder.Contains(akteur));
    }

    /// <summary>Alle Kontrollen, für die die Person zuständig ist.</summary>
    public async Task<IReadOnlyList<Fahrzeugkontrolle>> FuerAsync(Guid akteur, CancellationToken ct)
    {
        var vorlagen = (await speicher.ChecklistenAsync(ct)).Where(v => v.Aktiv && v.Zeitpunkt == Checklistenkatalog.Periodisch).OrderBy(v => v.Reihenfolge).ToList();
        if (vorlagen.Count == 0)
        {
            return [];
        }

        var zustaendig = new List<Checkliste>();
        foreach (var v in vorlagen)
        {
            if (await ZustaendigAsync(v, akteur, ct))
            {
                zustaendig.Add(v);
            }
        }

        if (zustaendig.Count == 0)
        {
            return [];
        }

        var laeufe = await speicher.KontrollenAsync(ct);
        var liste = new List<Fahrzeugkontrolle>();
        foreach (var f in await fahrzeuge.FahrzeugeAsync(ct))
        {
            foreach (var v in zustaendig.Where(v => v.PeriodischFuer(f.ArtId)))
            {
                liste.Add(Stand(v, f, laeufe));
            }
        }

        return liste;
    }

    public static Fahrzeugkontrolle Stand(Checkliste v, FahrzeugEintrag f, IReadOnlyList<Checklistenlauf> laeufe)
    {
        var eigene = laeufe.Where(l => l.ChecklisteId == v.Id && l.FahrzeugId == f.Id).ToList();
        var offen = eigene.Where(l => l.Erledigt is null).OrderByDescending(l => l.Erstellt).FirstOrDefault();
        var letzte = eigene.Where(l => l.Erledigt is not null).Max(l => l.Erledigt);
        return new Fahrzeugkontrolle(v, f, offen, letzte, letzte?.AddDays(v.IntervallTage ?? 1));
    }
}

/// <summary>Fällige Fahrzeugkontrollen im Kalender (CL-07, EI-40, Kategorie «Fahrzeugkontrollen»).</summary>
internal sealed class FahrzeugkontrollenKalender(Fahrzeugkontrollen kontrollen, TimeProvider zeit) : IKalenderQuelle
{
    public async Task<IReadOnlyList<KalenderEintragDto>> EintraegeAsync(Guid akteur, DateTimeOffset von, DateTimeOffset bis, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var liste = new List<KalenderEintragDto>();
        foreach (var k in await kontrollen.FuerAsync(akteur, ct))
        {
            // Überfällige Kontrollen erscheinen heute, wenn heute im Zeitraum liegt.
            var ueberfaellig = k.IstFaellig(jetzt);
            var tag = ueberfaellig ? jetzt : k.Faellig!.Value;
            if (tag >= von && tag < bis)
            {
                liste.Add(new KalenderEintragDto(
                    "fahrzeugkontrolle", akteur, tag, null, $"{k.Fahrzeug.Name}: {k.Vorlage.Name}", null, ueberfaellig ? "ueberfaellig" : null, k.Fahrzeug.Id));
            }
        }

        return liste;
    }
}
