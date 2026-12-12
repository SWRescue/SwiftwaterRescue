using Microsoft.EntityFrameworkCore;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Infrastructure.Persistenz;

/// <summary>
/// Konten, Mitgliedschaften und Sitzungen aus dem gemeinsamen Katalog für Auszug und Export (RC-07, RC-08):
/// nur Konten mit Mitgliedschaft im aktuellen Mandanten, ohne Passwort, Schlüssel und Token.
/// </summary>
internal sealed class KontenDatenexport(IdentitaetDbContext db, IMandantKontext mandant) : IDatenexport
{
    private const string Modul = "Identitaet";

    public async Task<Exportteil> ExportierenAsync(Exportumfang umfang, CancellationToken ct)
    {
        var mitgliedschaften = await db.Mitgliedschaften.AsNoTracking()
            .Where(m => m.MandantId == mandant.MandantId)
            .ToListAsync(ct);
        if (umfang.Person is { } p)
        {
            mitgliedschaften = mitgliedschaften.Where(m => m.KontoId.Wert == p).ToList();
        }

        var ids = mitgliedschaften.Select(m => m.KontoId).Distinct().ToList();
        var konten = await db.Konten.AsNoTracking().Where(k => ids.Contains(k.Id)).OrderBy(k => k.Name).ToListAsync(ct);

        var tabellen = new List<Exporttabelle>
        {
            new(Modul, "Konten",
                ["Id", "Anmeldename", "Name", "Email", "Sprache", "Geschwindigkeit", "Profilbild", "ZweiFaktor", "Aktiv", "ErstelltAm", "LetzteAnmeldungAm", "PasswortGeaendertAm"],
                konten.Select(k => (IReadOnlyList<object?>)[
                    k.Id.Wert, k.Anmeldename, k.Name, k.Email, k.Sprache, k.Geschwindigkeit, k.Profilbild is null ? null : "profilbild",
                    k.TotpSchluessel is not null, k.Aktiv, k.ErstelltAm, k.LetzteAnmeldungAm, k.PasswortGeaendertAm]).ToList()),
            new(Modul, "Mitgliedschaften",
                ["KontoId", "Status", "ErstelltAm", "DeaktiviertAm", "Telefon"],
                mitgliedschaften.Select(m => (IReadOnlyList<object?>)[m.KontoId.Wert, m.Status.ToString(), m.ErstelltAm, m.DeaktiviertAm, m.Telefon]).ToList()),
        };
        var dateien = new List<Exportdatei>();
        if (umfang.Person is { } person)
        {
            var kontoId = new KontoId(person);
            var sitzungen = await db.Sitzungen.AsNoTracking().Where(s => s.KontoId == kontoId).OrderBy(s => s.ErstelltAm).ToListAsync(ct);
            tabellen.Add(new(Modul, "Sitzungen",
                ["Art", "Geraet", "AppVersion", "ErstelltAm", "ZuletztVerwendetAm", "BeendetAm"],
                sitzungen.Select(s => (IReadOnlyList<object?>)[s.Art.ToString(), s.Geraet, s.AppVersion, s.ErstelltAm, s.ZuletztVerwendetAm, s.BeendetAm]).ToList()));
            if (konten.FirstOrDefault()?.Profilbild is { } bild && Profilbilddatei(bild) is { } datei)
            {
                dateien.Add(datei);
            }
        }

        return new Exportteil(tabellen, dateien);
    }

    /// <summary>Profilbild aus der data-URL als Datei <c>profilbild.png</c> usw.</summary>
    internal static Exportdatei? Profilbilddatei(string dataUrl)
    {
        var komma = dataUrl.IndexOf(',', StringComparison.Ordinal);
        if (!dataUrl.StartsWith("data:image/", StringComparison.Ordinal) || komma < 0 || !dataUrl[..komma].EndsWith(";base64", StringComparison.Ordinal))
        {
            return null;
        }

        var art = dataUrl["data:image/".Length..dataUrl.IndexOf(';', StringComparison.Ordinal)];
        try
        {
            return new Exportdatei($"profilbild.{(art == "jpeg" ? "jpg" : art)}", Convert.FromBase64String(dataUrl[(komma + 1)..]));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
