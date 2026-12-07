using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Rollen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Gemeinsam;

/// <summary>
/// Berechtigung eines Kontos im Mandanten der Anfrage: Mitgliedschaft und Richtlinie aus dem Katalog,
/// Rollen aus der Datenbank des Mandanten. Je Anfrage einmal gelesen.
/// </summary>
public sealed class BerechtigungenDienst(IKatalogSpeicher katalog, IRollenSpeicher rollen, IMandantKontext mandant) : IBerechtigungen
{
    private readonly Dictionary<Guid, Berechtigung> _gelesen = [];

    public async Task<Berechtigung> ImMandantAsync(Guid kontoId, CancellationToken ct)
    {
        if (_gelesen.TryGetValue(kontoId, out var bekannt))
        {
            return bekannt;
        }

        var berechtigung = await LesenAsync(new KontoId(kontoId), ct);
        _gelesen[kontoId] = berechtigung;
        return berechtigung;
    }

    /// <summary>Wirksame Rechte aus Rollen (BE-01); der Systemadministrator hat alle (BE-03).</summary>
    public static (bool IstSystemadministrator, HashSet<string> Rechte) Wirksam(IEnumerable<Benutzerrolle> rollen)
    {
        var liste = rollen.ToList();
        var istAdmin = liste.Any(r => r.IstSystemadministrator);
        return (istAdmin, liste.SelectMany(r => r.WirksameRechte(Rechtekatalog.Schluessel)).ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>BE-04: Niemand vergibt Rechte über die eigenen hinaus.</summary>
    public static bool Umfasst(Berechtigung akteur, IEnumerable<string> rechte)
    {
        ArgumentNullException.ThrowIfNull(akteur);
        return akteur.IstSystemadministrator || rechte.All(akteur.Rechte.Contains);
    }

    private async Task<Berechtigung> LesenAsync(KontoId kontoId, CancellationToken ct)
    {
        if (!mandant.IstGesetzt)
        {
            return Berechtigung.Keine;
        }

        var mitgliedschaft = await katalog.MitgliedschaftAsync(kontoId, mandant.MandantId, ct);
        var konto = mitgliedschaft is { IstAktiv: true } ? await katalog.KontoAsync(kontoId, ct) : null;
        if (konto is not { Aktiv: true })
        {
            return Berechtigung.Keine;
        }

        var richtlinie = await katalog.RichtlinieAsync(mandant.MandantId, ct);
        var zuweisungen = await rollen.ZuweisungenAsync(kontoId, ct);
        var alleRollen = await rollen.RollenAsync(ct);
        var (istAdmin, rechte) = Wirksam(alleRollen.Where(r => zuweisungen.Any(z => z.RolleId == r.Id)));
        return new Berechtigung(true, richtlinie is { ZweiFaktorVerlangt: true } && !konto.ZweiFaktorAktiv, istAdmin, rechte);
    }
}
