using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.Datenbank;

/// <summary>
/// Exportiert alle Tabellen eines Mandanten-DbContexts über das EF-Modell (RC-07, RC-08, ADR 0030):
/// <list type="bullet">
/// <item>Spalten mit Geheimnissen (Passwort, Hash, Schlüssel, Token, Secret, TOTP) fehlen immer.</item>
/// <item>Binärspalten werden als Dateien geliefert, sofern gewünscht, sonst leer gelassen.</item>
/// <item>Tabellen mit <see cref="INichtExportiert"/> fehlen.</item>
/// <item>Für den Auszug einer Person (bzw. die Sicherung eines Einsatzes, LO-23) zählen Zeilen, in denen das Konto (bzw. der Einsatz) als Wert oder in einem Text vorkommt, sowie
/// Zeilen, die über einen Fremdschlüssel auf eine solche Zeile verweisen (eine Stufe).</item>
/// </list>
/// Der globale Mandantenfilter gilt auch hier.
/// </summary>
public sealed class ModulDatenexport<TContext>(TContext db) : IDatenexport
    where TContext : MandantDbContext
{
    private static readonly string[] Geheim = ["passwort", "kennwort", "pushkennung", "hash", "geheimnis", "schluessel", "token", "secret", "totp"];

    private static readonly MethodInfo LadenMethode =
        typeof(ModulDatenexport<TContext>).GetMethod(nameof(LadenAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

    /// <summary>Name des Moduls im Export: der Name des DbContexts ohne «DbContext».</summary>
    public static string Modul => typeof(TContext).Name.Replace("DbContext", string.Empty, StringComparison.Ordinal);

    /// <summary>Ob eine Spalte mit diesem Namen nie exportiert wird.</summary>
    public static bool IstGeheim(string spalte) => Geheim.Any(g => spalte.Contains(g, StringComparison.OrdinalIgnoreCase));

    public async Task<Exportteil> ExportierenAsync(Exportumfang umfang, CancellationToken ct)
    {
        var typen = db.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && !t.IsOwned() && t.FindPrimaryKey() is not null && !t.HasSharedClrType)
            .Where(t => !typeof(INichtExportiert).IsAssignableFrom(t.ClrType))
            .OrderBy(t => t.GetTableName() ?? t.ClrType.Name, StringComparer.Ordinal)
            .ToList();
        // Auszug einer Person bzw. Sicherung eines Einsatzes: Zeilen mit dieser Kennung, dazu abhängige Zeilen
        var auswahl = umfang.Person ?? umfang.Einsatz;
        var ergebnis = new Dictionary<IEntityType, Tabelle>();
        foreach (var typ in typen)
        {
            var zeilen = await AlleAsync(typ, ct);
            ergebnis[typ] = new Tabelle(typ, auswahl is { } p ? zeilen.Where(z => Betrifft(typ, z, p)).ToList() : zeilen);
        }

        if (auswahl is not null)
        {
            await AbhaengigeErgaenzenAsync(typen, ergebnis, ct);
        }

        var dateien = new List<Exportdatei>();
        var tabellen = ergebnis.Values
            .Where(t => auswahl is null || t.Zeilen.Count > 0)
            .Select(t => AlsTabelle(t, umfang.Dateien, dateien))
            .ToList();
        db.ChangeTracker.Clear();
        return new Exportteil(tabellen, dateien);
    }

    private async Task<List<object>> AlleAsync(IEntityType typ, CancellationToken ct) =>
        await (Task<List<object>>)LadenMethode.MakeGenericMethod(typ.ClrType).Invoke(this, [ct])!;

    private async Task<List<object>> LadenAsync<T>(CancellationToken ct)
        where T : class =>
        (await db.Set<T>().AsNoTracking().ToListAsync(ct)).Cast<object>().ToList();

    /// <summary>Zeilen, die über einen Fremdschlüssel auf eine bereits gewählte Zeile verweisen (z. B. die Aufnahme einer Durchsage).</summary>
    private async Task AbhaengigeErgaenzenAsync(List<IEntityType> typen, Dictionary<IEntityType, Tabelle> ergebnis, CancellationToken ct)
    {
        foreach (var typ in typen)
        {
            var verweise = typ.GetForeignKeys()
                .Where(fk => ergebnis.TryGetValue(fk.PrincipalEntityType.GetRootType(), out var t) && t.Zeilen.Count > 0 && fk.PrincipalEntityType.GetRootType() != typ)
                .ToList();
            if (verweise.Count == 0)
            {
                continue;
            }

            var vorhanden = ergebnis[typ].Zeilen.ToHashSet(ReferenceEqualityComparer.Instance);
            var schluessel = verweise.ToDictionary(
                fk => fk,
                fk => ergebnis[fk.PrincipalEntityType.GetRootType()].Zeilen.Select(z => Werte(fk.PrincipalKey.Properties, z)).ToHashSet());
            var zusaetzlich = (await AlleAsync(typ, ct))
                .Where(z => verweise.Any(fk => schluessel[fk].Contains(Werte(fk.Properties, z))))
                .Where(z => !vorhanden.Contains(z));
            ergebnis[typ] = ergebnis[typ] with { Zeilen = [.. ergebnis[typ].Zeilen, .. zusaetzlich] };
        }
    }

    private static string Werte(IReadOnlyList<IProperty> eigenschaften, object zeile) =>
        string.Join('|', eigenschaften.Select(p => Format(Wert(p, zeile))));

    private static string Format(object? wert) => wert switch
    {
        null => string.Empty,
        IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => wert.ToString() ?? string.Empty,
    };

    private static IEnumerable<IProperty> Eigenschaften(IEntityType typ) =>
        typ.GetDerivedTypesInclusive().SelectMany(t => t.GetDeclaredProperties()).Where(p => !p.IsShadowProperty());

    private static bool Betrifft(IEntityType typ, object zeile, Guid person)
    {
        var text = person.ToString("D");
        foreach (var p in Eigenschaften(typ).Where(p => p.DeclaringType.ClrType.IsInstanceOfType(zeile)))
        {
            switch (Wert(p, zeile))
            {
                case Guid g when g == person:
                case string s when s.Contains(text, StringComparison.OrdinalIgnoreCase):
                    return true;
                default:
                    break;
            }
        }

        return false;
    }

    /// <summary>Wert einer Eigenschaft in der Form der Datenbank (z. B. <c>Guid</c> statt <c>KontoId</c>).</summary>
    private static object? Wert(IProperty p, object zeile)
    {
        var wert = p.GetGetter().GetClrValueUsingContainingEntity(zeile);
        var konverter = p.GetValueConverter() ?? p.GetTypeMapping().Converter;
        return wert is not null && konverter is not null ? konverter.ConvertToProvider(wert) : wert;
    }

    private static Exporttabelle AlsTabelle(Tabelle t, bool mitDateien, List<Exportdatei> dateien)
    {
        var name = t.Typ.GetTableName() ?? t.Typ.ClrType.Name;
        var spalten = Eigenschaften(t.Typ)
            .Where(p => p.Name != nameof(IMandantGebunden.TenantId) && !IstGeheim(p.Name))
            .GroupBy(p => p.Name)
            .Select(g => g.First())
            .ToList();
        var schluessel = t.Typ.FindPrimaryKey()!.Properties;
        var zeilen = new List<IReadOnlyList<object?>>(t.Zeilen.Count);
        foreach (var zeile in t.Zeilen)
        {
            var werte = new object?[spalten.Count];
            for (var i = 0; i < spalten.Count; i++)
            {
                var p = spalten[i];
                if (!p.DeclaringType.ClrType.IsInstanceOfType(zeile))
                {
                    continue;
                }

                var wert = Wert(p, zeile);
                if (wert is byte[] inhalt)
                {
                    wert = null;
                    if (mitDateien && inhalt.Length > 0)
                    {
                        var pfad = $"dateien/{Modul}/{name}/{Werte(schluessel, zeile)}_{p.Name}{Endung(inhalt)}";
                        dateien.Add(new Exportdatei(pfad, inhalt));
                        wert = pfad;
                    }
                }

                werte[i] = wert;
            }

            zeilen.Add(werte);
        }

        return new Exporttabelle(Modul, name, spalten.Select(p => p.Name).ToList(), zeilen);
    }

    /// <summary>Dateiendung nach den ersten Bytes; unbekannt als <c>.bin</c>.</summary>
    public static string Endung(ReadOnlySpan<byte> d) => d switch
    {
        [0x89, 0x50, 0x4E, 0x47, ..] => ".png",
        [0xFF, 0xD8, 0xFF, ..] => ".jpg",
        [0x25, 0x50, 0x44, 0x46, ..] => ".pdf",
        [0x1A, 0x45, 0xDF, 0xA3, ..] => ".webm",
        [0x4F, 0x67, 0x67, 0x53, ..] => ".ogg",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => ".webp",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x41, 0x56, 0x45, ..] => ".wav",
        [0x50, 0x4B, 0x03, 0x04, ..] => ".zip",
        [_, _, _, _, 0x66, 0x74, 0x79, 0x70, ..] => ".m4a",
        _ => ".bin",
    };

    private sealed record Tabelle(IEntityType Typ, List<object> Zeilen);
}
