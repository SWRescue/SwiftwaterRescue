using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Npgsql;
using Swiftwater.Geodaten.Application;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;

namespace Swiftwater.Geodaten.Infrastructure.Quellen;

/// <summary>
/// Eigene PostgreSQL-Datenbank mit PostGIS, gefüllt aus dem OSM-Auszug der Schweiz (scripts/postgis). Verbindung nur aus der
/// Konfiguration; Meldungen ohne Verbindungsdaten.
/// </summary>
internal sealed class PostGisQuelle(IConfiguration konfiguration, IOptions<GeodatenKonfiguration> optionen) : IDatenbankquelle, IDisposable
{
    private readonly Lazy<NpgsqlDataSource?> _quelle = new(() =>
        konfiguration.GetConnectionString(GeodatenKonfiguration.PostGisVerbindung) is { Length: > 0 } v ? NpgsqlDataSource.Create(v) : null);

    private PostGisKonfiguration K => optionen.Value.PostGis;

    public Quelle Art => Quelle.PostGis;

    public bool Eingerichtet => konfiguration.GetConnectionString(GeodatenKonfiguration.PostGisVerbindung) is { Length: > 0 }
        && GeodatenKonfiguration.TabelleGueltig(K.Tabelle) && GeodatenKonfiguration.TabelleGueltig(K.ObjektTabelle);

    public DatenbankquelleDto Beschreibung(bool an)
    {
        string? ziel = null;
        if (konfiguration.GetConnectionString(GeodatenKonfiguration.PostGisVerbindung) is { Length: > 0 } v)
        {
            try
            {
                var b = new NpgsqlConnectionStringBuilder(v);
                ziel = $"{b.Host}/{b.Database}";
            }
            catch (ArgumentException)
            {
                ziel = "?";
            }
        }

        return new DatenbankquelleDto(Eingerichtet, an, ziel, K.Tabelle, K.ObjektTabelle, false);
    }

    public async Task<IReadOnlyList<Gewaesserlinie>> LinienAsync(Ausschnitt a, CancellationToken ct)
    {
        try
        {
            await using var verbindung = await OeffnenAsync(ct);
            return await LinienAsync(verbindung, a, ct);
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or JsonException or TimeoutException)
        {
            throw new QuellenException(Meldung(ex), ex);
        }
    }

    public async Task<IReadOnlyList<ObjektAmGewaesser>> ObjekteAsync((double Sued, double West, double Nord, double Ost) r, CancellationToken ct)
    {
        try
        {
            await using var verbindung = await OeffnenAsync(ct);
            await using var cmd = new NpgsqlCommand(
                $"SELECT osm_type, osm_id, kind, name, water, tags::text tg, ST_AsGeoJSON(geom, 7) g FROM {Tabelle(K.ObjektTabelle)} "
                + $"WHERE geom && ST_MakeEnvelope($1, $2, $3, $4, 4326) LIMIT {Objektarten.MaxJeKachel + 1}", verbindung);
            Werte(cmd, r.West, r.Sued, r.Ost, r.Nord);
            var objekte = new List<ObjektAmGewaesser>();
            var zeilen = 0;
            await using var leser = await cmd.ExecuteReaderAsync(ct);
            while (await leser.ReadAsync(ct))
            {
                if (++zeilen > Objektarten.MaxJeKachel)
                {
                    throw new QuellenException("Zu viele Objekte im Ausschnitt");
                }

                var typ = leser.IsDBNull(0) ? "X" : leser.GetString(0);
                var id = leser.IsDBNull(1) ? 0 : Convert.ToInt64(leser.GetValue(1), CultureInfo.InvariantCulture);
                using var tags = JsonDocument.Parse(leser.IsDBNull(5) ? "{}" : leser.GetString(5));
                using var g = JsonDocument.Parse(leser.IsDBNull(6) ? "null" : leser.GetString(6));
                var referenz = char.ToUpperInvariant(typ.Length > 0 ? typ[0] : 'X') + id.ToString(CultureInfo.InvariantCulture);
                if (Objektarten.Objekt(referenz, leser.IsDBNull(2) ? "" : leser.GetString(2), leser.IsDBNull(3) ? null : leser.GetString(3),
                        leser.IsDBNull(4) ? null : leser.GetString(4), GeoJson.Merkmale(tags.RootElement), GeoJson.Geometrie(g.RootElement)) is { } o)
                {
                    objekte.Add(o);
                }
            }

            return objekte;
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or JsonException or TimeoutException)
        {
            throw new QuellenException(Meldung(ex), ex);
        }
    }

    public async Task<QuellentestDto> TestenAsync(Punkt punkt, CancellationToken ct)
    {
        var uhr = Stopwatch.StartNew();
        string? version = null;
        int? srid = null;
        long? zeilen = null;
        try
        {
            await using var verbindung = await OeffnenAsync(ct);
            version = (await Wert(verbindung, "SELECT PostGIS_Lib_Version()", [], ct))?.ToString();
            if (await Wert(verbindung, "SELECT to_regclass($1)::text", [Tabelle(K.Tabelle)], ct) is null or DBNull)
            {
                throw new QuellenException($"Tabelle {K.Tabelle} nicht gefunden");
            }

            var teile = K.Tabelle.Split('.');
            srid = Convert.ToInt32(await Wert(verbindung, "SELECT Find_SRID($1, $2, 'geom')", [teile.Length > 1 ? teile[0] : "public", teile[^1]], ct), CultureInfo.InvariantCulture);
            if (srid != 4326)
            {
                throw new QuellenException($"Spalte geom hat SRID {srid}, nötig ist 4326 (WGS84)");
            }

            zeilen = Convert.ToInt64(await Wert(verbindung, "SELECT reltuples::bigint FROM pg_class WHERE oid = to_regclass($1)", [Tabelle(K.Tabelle)], ct), CultureInfo.InvariantCulture);
            var abfrage = Stopwatch.StartNew();
            var linien = await LinienAsync(verbindung, Ausschnitt.Umkreis(5000, punkt.Breite, punkt.Laenge).Wert, ct);
            var wege = Gewaessernetz.AusLinien(linien);
            return new QuellentestDto(true, null, null, version, srid, zeilen, wege.Count, Namen(wege), (int)uhr.ElapsedMilliseconds, (int)abfrage.ElapsedMilliseconds);
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or JsonException or TimeoutException or QuellenException or InvalidCastException)
        {
            return new QuellentestDto(false, ex is QuellenException ? ex.Message : Meldung(ex), null, version, srid, zeilen, 0, [], (int)uhr.ElapsedMilliseconds, null);
        }
    }

    internal static IReadOnlyList<string> Namen(IReadOnlyList<Gewaesserweg> wege) =>
        [.. wege.Select(w => w.Name).OfType<string>().Distinct().Take(8)];

    private async Task<NpgsqlConnection> OeffnenAsync(CancellationToken ct) =>
        _quelle.Value is { } q ? await q.OpenConnectionAsync(ct) : throw new QuellenException("PostGIS ist nicht eingerichtet");

    private async Task<IReadOnlyList<Gewaesserlinie>> LinienAsync(NpgsqlConnection verbindung, Ausschnitt a, CancellationToken ct)
    {
        var t = Tabelle(K.Tabelle);
        const string Basis = "SELECT id, waterway, name, ST_AsGeoJSON(geom, 7) g FROM {0} WHERE waterway IN ('river','stream','canal') AND ";
        await using var cmd = new NpgsqlCommand { Connection = verbindung, CommandTimeout = 30 };
        if (a.Radius is { } r)
        {
            var grad = r / 111_320.0 / Math.Max(.05, Math.Cos(a.Breite * Math.PI / 180));
            cmd.CommandText = string.Format(CultureInfo.InvariantCulture, Basis, t)
                + "geom && ST_Expand(ST_SetSRID(ST_MakePoint($1, $2), 4326), $3) AND ST_DWithin(geom::geography, ST_SetSRID(ST_MakePoint($1, $2), 4326)::geography, $4) LIMIT 50001";
            Werte(cmd, a.Laenge, a.Breite, grad, (double)r);
        }
        else
        {
            cmd.CommandText = string.Format(CultureInfo.InvariantCulture, Basis, t)
                + "geom && ST_MakeEnvelope($1, $2, $3, $4, 4326) AND ST_Intersects(geom, ST_MakeEnvelope($1, $2, $3, $4, 4326)) LIMIT 50001";
            Werte(cmd, a.West, a.Sued, a.Ost, a.Nord);
        }

        var linien = new List<Gewaesserlinie>();
        await using var leser = await cmd.ExecuteReaderAsync(ct);
        while (await leser.ReadAsync(ct))
        {
            if (linien.Count >= Gewaessernetz.MaxWege)
            {
                throw new QuellenException("Zu viele Gewässer im Ausschnitt");
            }

            using var g = JsonDocument.Parse(leser.IsDBNull(3) ? "null" : leser.GetString(3));
            long? id = leser.IsDBNull(0) ? null : long.TryParse(Convert.ToString(leser.GetValue(0), CultureInfo.InvariantCulture), out var z) ? z : null;
            if (GeoJson.Geometrie(g.RootElement) is { Typ: "LineString" or "MultiLineString" } geo)
            {
                linien.Add(new Gewaesserlinie(id, leser.IsDBNull(1) ? "" : leser.GetString(1), leser.IsDBNull(2) ? null : leser.GetString(2), geo.Teile));
            }
        }

        return linien;
    }

    private static void Werte(NpgsqlCommand cmd, params double[] werte)
    {
        foreach (var w in werte)
        {
            cmd.Parameters.Add(new NpgsqlParameter { Value = w });
        }
    }

    private static async Task<object?> Wert(NpgsqlConnection v, string sql, object[] werte, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, v);
        foreach (var w in werte)
        {
            cmd.Parameters.Add(new NpgsqlParameter { Value = w });
        }

        return await cmd.ExecuteScalarAsync(ct);
    }

    /// <summary>Tabellenname in Anführungszeichen; nur geprüfte Namen aus der Konfiguration.</summary>
    private static string Tabelle(string name) =>
        GeodatenKonfiguration.TabelleGueltig(name)
            ? string.Join('.', name.Split('.').Select(t => $"\"{t}\""))
            : throw new QuellenException("Ungültiger Tabellenname in der Konfiguration");

    private static string Meldung(Exception ex)
    {
        var m = ex is PostgresException p ? p.MessageText : ex is NpgsqlException n && n.InnerException is { } i ? i.Message : ex.Message;
        m = string.Join(' ', m.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return m.Length > 150 ? m[..150] : m.Length == 0 ? "Fehler" : m;
    }

    public void Dispose()
    {
        if (_quelle.IsValueCreated)
        {
            _quelle.Value?.Dispose();
        }
    }
}
