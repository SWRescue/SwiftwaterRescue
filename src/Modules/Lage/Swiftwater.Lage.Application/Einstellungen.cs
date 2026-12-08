using Swiftwater.Geodaten.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

/// <summary>Einstellungen der Lage für die Einsatz-App; ohne Einsatztyp die allgemeinen Kartenanbieter.</summary>
public sealed record LageeinstellungenAbfrage(Guid? EinsatztypId);

public sealed record LageverwaltungAbfrage;

public sealed record KarteAendernBefehl(KarteneinstellungenDto Daten);

public sealed record LagefunktionenAendernBefehl(LagefunktionenDto Daten);

public sealed record ObjektartenAendernBefehl(IReadOnlyList<ObjektartVorgabeDto> Vorgaben);

/// <summary>
/// Einstellungen der Lage: Karte (KA-13 bis KA-15, MB-13), Funktionen (Navigation, Vergleichsgeschwindigkeiten,
/// abgesuchte Strecken) und Vorgaben je Objektart (MB-16). Die Rechte prüfen die Endpunkte.
/// </summary>
public sealed class Einstellungen(ILageSpeicher speicher, IEigeneKarte eigeneKarte, IGeodaten geodaten) :
    IHandler<LageeinstellungenAbfrage, LageeinstellungenDto>,
    IHandler<LageverwaltungAbfrage, LageverwaltungDto>,
    IHandler<KarteAendernBefehl, Erledigt>,
    IHandler<LagefunktionenAendernBefehl, Erledigt>,
    IHandler<ObjektartenAendernBefehl, Erledigt>
{
    /// <summary>Einstellungen für ein Gerät; Objektarten ohne Vorgabe werden im Einsatz angeboten.</summary>
    public static LageeinstellungenDto FuerApp(Lageeinstellungen e, Guid? einsatztypId, string? eigeneKarte, IEnumerable<string> arten)
    {
        var (karten, standard) = e.KartenFuer(einsatztypId, eigeneKarte is not null);
        var anbieter = karten.Select(k => Kataloge.Kartenanbieter.First(a => a.Schluessel == k).AlsDto(eigeneKarte)).ToList();
        var vorgaben = e.Objektarten.ToDictionary(v => v.Art);
        return new LageeinstellungenDto(
            anbieter, standard, e.Koordinatensystem, e.StandortNaeheKm,
            [.. e.AktiveSymbole.Select(s => s.AlsDto())], e.OhneSymbol,
            e.NavigationsApps, e.NavigationsApps.Contains(e.NavigationStandard) ? e.NavigationStandard : e.NavigationsApps[0],
            e.Vergleichsgeschwindigkeiten,
            [.. arten.Where(a => !vorgaben.TryGetValue(a, out var v) || v.ImEinsatz)]);
    }

    public async Task<Result<LageeinstellungenDto>> Handle(LageeinstellungenAbfrage anfrage, CancellationToken ct) =>
        FuerApp(await speicher.EinstellungenAsync(ct), anfrage.EinsatztypId, eigeneKarte.Url, geodaten.Arten.Select(a => a.Schluessel));

    public async Task<Result<LageverwaltungDto>> Handle(LageverwaltungAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var url = eigeneKarte.Url;
        return new LageverwaltungDto(
            new KarteneinstellungenDto(
                e.Karten, e.KartenReihenfolge, e.StandardKarte,
                [.. e.KartenJeTyp.Select(t => new TypKartenDto(t.EinsatztypId, t.Aus, t.Standard))],
                e.Koordinatensystem, e.StandortNaeheKm, e.Symbolsaetze, e.SymboleAus, e.OhneSymbol),
            new LagefunktionenDto(e.NavigationAus, e.NavigationStandard, e.Vergleichsgeschwindigkeiten, e.AbsucheSichtweite, e.AbsucheVerblassen),
            [.. e.Objektarten.Select(v => new ObjektartVorgabeDto(v.Art, v.KategorieId, v.Eigenschaften, v.Farbe, v.Kuerzel, v.ImEinsatz, v.NurPunkt))],
            [.. Kataloge.Kartenanbieter.Select(k => new KartenkatalogDto(
                k.AlsDto(url), k.Website, k.Bedingungen, k.Lizenz, k.Gebiet, k.Hinweis, k.Schluessel != Kataloge.EigeneKarte || url is not null))],
            [.. Kataloge.Symbole.Select(s => s.AlsDto())],
            [.. Kataloge.Symbolsaetze.Select(s => new[] { s.Schluessel, s.Name })],
            Kataloge.NavigationsApps,
            Kataloge.Koordinatensysteme);
    }

    public async Task<Result<Erledigt>> Handle(KarteAendernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var e = await speicher.EinstellungenAsync(ct);
        var r = e.KarteAendern(new KarteAngaben(
            d.Karten ?? [], d.Reihenfolge ?? [], d.StandardKarte ?? string.Empty,
            [.. (d.KartenJeTyp ?? []).Select(t => new TypKarten(t.EinsatztypId, t.Aus ?? [], t.Standard))],
            d.Koordinatensystem ?? string.Empty, d.StandortNaeheKm, d.Symbolsaetze ?? [], d.SymboleAus ?? [], d.OhneSymbol));
        return await SpeichernAsync(r, ct);
    }

    public async Task<Result<Erledigt>> Handle(LagefunktionenAendernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var e = await speicher.EinstellungenAsync(ct);
        var r = e.FunktionenAendern(d.NavigationAus ?? [], d.NavigationStandard ?? string.Empty, d.Vergleichsgeschwindigkeiten ?? [], d.AbsucheSichtweite, d.AbsucheVerblassen);
        return await SpeichernAsync(r, ct);
    }

    public async Task<Result<Erledigt>> Handle(ObjektartenAendernBefehl anfrage, CancellationToken ct)
    {
        var kategorien = (await speicher.KategorienAsync(ct)).Select(k => k.Id).ToHashSet();
        var eigenschaften = (await speicher.EigenschaftenAsync(ct)).Select(k => k.Id).ToHashSet();
        var vorgaben = (anfrage.Vorgaben ?? []).Select(v => new ObjektartVorgabe(
            v.Art ?? string.Empty,
            v.KategorieId is { } k && kategorien.Contains(k) ? k : null,
            [.. (v.Eigenschaften ?? []).Where(eigenschaften.Contains)],
            v.Farbe, v.Kuerzel, v.ImEinsatz, v.NurPunkt)).ToList();
        var e = await speicher.EinstellungenAsync(ct);
        var r = e.ObjektartenAendern(vorgaben, [.. geodaten.Arten.Select(a => a.Schluessel)]);
        return await SpeichernAsync(r, ct);
    }

    private async Task<Result<Erledigt>> SpeichernAsync(Result r, CancellationToken ct)
    {
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}
