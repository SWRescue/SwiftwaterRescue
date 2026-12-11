using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

/// <summary>Lagebild der öffentlichen Ansicht zum Token (OE-02).</summary>
public sealed record OeffentlichesLagebildAbfrage(string Token);

/// <summary>Gewässernetz um einen Ausgangspunkt des Suchgebiets der öffentlichen Ansicht (OE-02).</summary>
public sealed record OeffentlichesGewaessernetzAbfrage(string Token, double Radius, double Breite, double Laenge);

/// <summary>
/// Lage für die öffentliche Ansicht: Lagebild ohne Personenbezug, wirksame Flusssperren ohne Namen und das Gewässernetz
/// nur um einen PLS des laufenden Einsatzes, damit der Link kein offener Zugang zu den Geodaten ist.
/// </summary>
public sealed class OeffentlicheLage(ILageSpeicher speicher, IEinsatzZugriff einsaetze, LageImEinsatz lage, IGeodaten geodaten) :
    IHandler<OeffentlichesLagebildAbfrage, OeffentlichesLagebildDto>,
    IHandler<OeffentlichesGewaessernetzAbfrage, GewaessernetzDto>
{
    public const double RadiusMin = 5000;
    public const double RadiusMax = 30000;

    private static readonly Fehler KeinPls = Fehler.NichtGefunden("oeffentlich.kein_pls", "Kein PLS für das Suchgebiet.");

    public async Task<Result<OeffentlichesLagebildDto>> Handle(OeffentlichesLagebildAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await einsaetze.OeffentlichAsync(anfrage.Token, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var bild = await lage.LagebildAsync(geladen.Wert, ct);
        bild = bild with
        {
            Markierungen = [.. bild.Markierungen.Select(m => m with { ErstelltVon = null })],
            Absuche = null,
        };
        return new OeffentlichesLagebildDto(bild, await SperrenAsync(bild.Flusssperren, ct));
    }

    public async Task<Result<GewaessernetzDto>> Handle(OeffentlichesGewaessernetzAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await einsaetze.OeffentlichAsync(anfrage.Token, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var z = geladen.Wert;
        if (!z.FunktionAn(LageImEinsatz.Suchgebiet))
        {
            return Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");
        }

        var l = await speicher.LageAsync(z.Id, ct);
        var punkte = new List<(double B, double L)>();
        if (l is { PlsBreite: { } b, PlsLaenge: { } ln })
        {
            punkte.Add((b, ln));
        }

        if (z.FunktionAn(LageImEinsatz.Rettlinge) && l is not null)
        {
            var vermisst = z.Rettlinge.Where(r => r.Stand == "Vermisst").Select(r => r.Id).ToHashSet();
            punkte.AddRange(l.Rettlinge.Where(r => vermisst.Contains(r.RettlingId)).Select(r => (r.Breite, r.Laenge)));
        }

        if (!punkte.Any(p => Math.Abs(p.B - anfrage.Breite) < 1e-6 && Math.Abs(p.L - anfrage.Laenge) < 1e-6))
        {
            return KeinPls;
        }

        var radius = Math.Ceiling(Math.Clamp(anfrage.Radius, RadiusMin, RadiusMax) / 1000) * 1000;
        return await geodaten.GewaessernetzAsync(new AusschnittAnfrage(radius, anfrage.Breite, anfrage.Laenge, null, null, null, null), ct);
    }

    /// <summary>Feste Standorte mit einer aktiven Eigenschaft «Sperre», ausser einzeln ausgenommen (SG-17, SG-18).</summary>
    private async Task<IReadOnlyList<OeffentlicheSperreDto>> SperrenAsync(FlusssperrenDto? s, CancellationToken ct)
    {
        if (s is not { An: true })
        {
            return [];
        }

        var sperrend = (await speicher.EigenschaftenAsync(ct)).Where(e => e.Wirkung == Wirkung.Sperre && e.Aktiv).Select(e => e.Id).ToHashSet();
        var aus = s.Aus.ToHashSet();
        return [.. (await speicher.StandorteAsync(ct))
            .Where(f => f.Aktiv && !aus.Contains(f.Id) && f.Eigenschaften.Any(sperrend.Contains))
            .Select(f => new OeffentlicheSperreDto(f.Breite, f.Laenge, f.Form.AlsDto(), f.Punkte.AlsDto()))];
    }
}
