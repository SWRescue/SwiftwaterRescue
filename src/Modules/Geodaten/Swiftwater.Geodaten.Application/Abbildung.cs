using System.Text.Json;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Application;

internal static class Abbildung
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Schluessel(Quelle q) => q switch
    {
        Quelle.PostGis => "postgis",
        Quelle.PostGisApi => "pgapi",
        _ => "overpass",
    };

    public static Quelle? AusSchluessel(string s) => s switch
    {
        "postgis" => Quelle.PostGis,
        "pgapi" => Quelle.PostGisApi,
        "overpass" => Quelle.Overpass,
        _ => null,
    };

    public static double[] Feld(Punkt p) => [p.Breite, p.Laenge];

    public static GewaesserwegDto AlsDto(this Gewaesserweg w) => new(w.Id, w.Knoten, [.. w.Punkte.Select(Feld)], w.Art, w.Name);

    public static ObjektDto AlsDto(this ObjektAmGewaesser o) =>
        new(o.Ref, o.Art, o.Name, o.Gewaesser, o.Merkmale, o.Breite, o.Laenge, o.Punkte?.Select(Feld).ToList(), o.Linie);

    public static Result<Ausschnitt> Ausschnitt(AusschnittAnfrage a) =>
        a switch
        {
            { Radius: { } r, Breite: { } b, Laenge: { } l } => Domain.Ausschnitt.Umkreis(r, b, l),
            { Sued: { } s, West: { } w, Nord: { } n, Ost: { } o } => Domain.Ausschnitt.Rechteck(s, w, n, o),
            _ => Fehler.Validierung("geodaten.ausschnitt_fehlt", "Ausschnitt fehlt: Umkreis (Radius, Breite, Länge) oder Rechteck (Süd, West, Nord, Ost)."),
        };
}
