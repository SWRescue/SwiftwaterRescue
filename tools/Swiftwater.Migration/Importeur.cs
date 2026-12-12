using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsatzkonfiguration.Domain;
using Swiftwater.Einsatzkonfiguration.Infrastructure.Persistenz;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Identitaet.Domain.Rollen;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Organisation;
using Swiftwater.Organisation.Domain.Ausbildung;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.Organisation.Domain.Gruppen;
using Swiftwater.Organisation.Domain.Verfuegbarkeit;
using Swiftwater.Organisation.Infrastructure.Persistenz.Verfuegbarkeit;
using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.Plattform.Infrastructure.Persistenz;
using Swiftwater.SharedKernel;
using OrganisationDb = Swiftwater.Organisation.Infrastructure.Persistenz.Organisation.OrganisationDbContext;

namespace Swiftwater.Migration;

/// <summary>
/// Übernimmt PHP-Datenbanken als Organisationen (ADR 0018). Alles entsteht über die Fabrikmethoden der Domäne,
/// damit dieselben Regeln gelten wie in der API; was sie ablehnt, steht im Bericht statt in der Datenbank.
/// Jede Quelle wird eine neue Organisation; gibt es die Kennung schon, bricht der Lauf vor dem Schreiben ab.
/// </summary>
public sealed class Importeur(IServiceProvider dienste, TimeProvider zeit)
{
    private const string Ersatzfarbe = "#6c757d";

    /// <summary>Einstellungen, die erst spätere Etappen übernehmen.</summary>
    private static readonly string[] SpaeterEinstellungen = ["sym"];

    private DateTimeOffset Jetzt => zeit.GetUtcNow();

    public async Task<Bericht> ImportierenAsync(IReadOnlyList<Quelle> quellen, IReadOnlyCollection<Kontopaar> paare, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(quellen);
        var bericht = new Bericht();
        var mandanten = await MandantenAnlegenAsync(quellen, bericht, ct);
        if (bericht.HatFehler)
        {
            return bericht;
        }

        var konten = await KontenAnlegenAsync(quellen, mandanten, Zuordnung.Personen(paare), bericht, ct);
        foreach (var quelle in quellen)
        {
            await OrganisationUebernehmenAsync(quelle, mandanten[quelle.Kennung], konten, bericht, ct);
        }

        return bericht;
    }

    private async Task<Dictionary<string, MandantId>> MandantenAnlegenAsync(IReadOnlyList<Quelle> quellen, Bericht bericht, CancellationToken ct)
    {
        using var scope = dienste.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlattformDbContext>();
        var ergebnis = new Dictionary<string, MandantId>(StringComparer.Ordinal);
        foreach (var quelle in quellen)
        {
            var mandant = Mandant.Anlegen(quelle.Kennung, quelle.Name, Jetzt);
            if (!mandant.IstErfolg)
            {
                bericht.Fehler(quelle.Kennung, $"Organisation: {mandant.Fehler!.Beschreibung}");
                continue;
            }

            var kennung = mandant.Wert.Kennung;
            if (await db.Mandanten.AnyAsync(m => m.Kennung == kennung, ct))
            {
                bericht.Fehler(quelle.Kennung, "Die Organisation gibt es schon; der Import legt nur neue Organisationen an.");
                continue;
            }

            db.Mandanten.Add(mandant.Wert);
            ergebnis[quelle.Kennung] = mandant.Wert.Id;
        }

        if (!bericht.HatFehler)
        {
            await db.SaveChangesAsync(ct);
            foreach (var quelle in quellen)
            {
                bericht.Zaehlen(quelle.Kennung, "Organisation");
            }
        }

        return ergebnis;
    }

    /// <summary>Ein Konto je Person: bestätigte Paare werden zusammengeführt, alle anderen bleiben getrennt.</summary>
    private async Task<Dictionary<KontoSchluessel, KontoId>> KontenAnlegenAsync(
        IReadOnlyList<Quelle> quellen, Dictionary<string, MandantId> mandanten,
        Dictionary<KontoSchluessel, KontoSchluessel> personen, Bericht bericht, CancellationToken ct)
    {
        using var scope = dienste.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentitaetDbContext>();
        var vergeben = (await db.Konten.Select(k => k.Anmeldename).ToListAsync(ct))
            .Select(Konto.Normalisieren).ToHashSet(StringComparer.Ordinal);

        var alle = quellen
            .SelectMany(q => q.Daten.Konten.Select(k => (Schluessel: new KontoSchluessel(q.Kennung, k.Id), Konto: k)))
            .ToList();
        var ergebnis = new Dictionary<KontoSchluessel, KontoId>();
        foreach (var person in alle.GroupBy(x => personen.GetValueOrDefault(x.Schluessel, x.Schluessel)))
        {
            // Zuletzt verwendetes Konto gibt Passwort, Anmeldename und Einstellungen vor.
            var vorlage = person.OrderByDescending(x => x.Konto.LetzteAnmeldung ?? -1).ThenBy(x => x.Schluessel.Kennung, StringComparer.Ordinal).First();
            var php = vorlage.Konto;
            var anmeldename = FreierAnmeldename(php.Anmeldename, vorlage.Schluessel.Kennung, vergeben);
            if (!string.Equals(anmeldename, php.Anmeldename.Trim(), StringComparison.Ordinal))
            {
                bericht.Hinweis(vorlage.Schluessel.Kennung, $"Anmeldename «{php.Anmeldename}» ist vergeben, neu «{anmeldename}».");
            }

            var neu = Konto.Anlegen(anmeldename, string.IsNullOrWhiteSpace(php.Name) ? anmeldename : php.Name, null, Jetzt);
            if (!neu.IstErfolg)
            {
                bericht.Fehler(vorlage.Schluessel.Kennung, $"Konto «{php.Anmeldename}»: {neu.Fehler!.Beschreibung}");
                continue;
            }

            var konto = neu.Wert;
            vergeben.Add(Konto.Normalisieren(anmeldename));
            KontoErgaenzen(konto, php, vorlage.Schluessel.Kennung, bericht);
            db.Konten.Add(konto);
            bericht.Zaehlen("Konten", person.Count() > 1 ? "zusammengeführt" : "einzeln");

            foreach (var (schluessel, kontoPhp) in person)
            {
                ergebnis[schluessel] = konto.Id;
                var mitgliedschaft = Mitgliedschaft.Aktiv(konto.Id, mandanten[schluessel.Kennung], Jetzt);
                if (!kontoPhp.Aktiv)
                {
                    mitgliedschaft.Deaktivieren(Jetzt);
                }

                db.Mitgliedschaften.Add(mitgliedschaft);
                bericht.Zaehlen(schluessel.Kennung, kontoPhp.Aktiv ? "Mitglieder aktiv" : "Mitglieder deaktiviert");
            }
        }

        await db.SaveChangesAsync(ct);
        return ergebnis;
    }

    private void KontoErgaenzen(Konto konto, PhpKonto php, string kennung, Bericht bericht)
    {
        if (!string.IsNullOrWhiteSpace(php.Hash))
        {
            // bcrypt aus PHP bleibt gültig und wird bei der ersten Anmeldung neu gehasht (PasswortHasher).
            konto.PasswortSetzen(php.Hash, php.WechselNoetig, Jetzt);
        }
        else
        {
            bericht.Zaehlen(kennung, "Konten ohne Passwort");
        }

        if (php.LetzteAnmeldung is > 0)
        {
            konto.Angemeldet(DateTimeOffset.FromUnixTimeSeconds(php.LetzteAnmeldung.Value));
        }

        var einheit = php.Geschwindigkeit switch
        {
            "ms" => "ms",
            "kmh" => "kmh",
            "both" or "beide" => "beide",
            _ => null,
        };
        var sprache = php.Sprache is "de" or "en" or "fr" or "it" ? php.Sprache : null;
        if (sprache is not null || einheit is not null)
        {
            _ = konto.EinstellungenAendern(sprache, einheit);
        }

        if (php.Foto is { Length: > 0 } foto && !konto.ProfilbildSetzen(foto).IstErfolg)
        {
            bericht.Hinweis(kennung, $"Profilbild von «{php.Anmeldename}» nicht übernommen (Format oder Grösse).");
        }

        if (php.TotpSchluessel is { Length: > 0 } schluessel)
        {
            // Der Base32-Schlüssel passt zum neuen Verfahren; die Wiederherstellungscodes nicht (anders gehasht).
            konto.ZweiFaktorVorbereiten(schluessel);
            konto.ZweiFaktorEinschalten(0, []);
            bericht.Zaehlen(kennung, "Zwei-Faktor übernommen (ohne Wiederherstellungscodes)");
        }
    }

    private static string FreierAnmeldename(string wunsch, string kennung, HashSet<string> vergeben)
    {
        var basis = wunsch.Trim();
        if (basis.Length < 2)
        {
            basis = $"person-{basis}";
        }

        if (!vergeben.Contains(Konto.Normalisieren(basis)))
        {
            return basis;
        }

        for (var i = 1; ; i++)
        {
            var kandidat = i == 1 ? $"{basis}.{kennung}" : $"{basis}.{kennung}{i}";
            if (!vergeben.Contains(Konto.Normalisieren(kandidat)))
            {
                return kandidat;
            }
        }
    }

    private async Task OrganisationUebernehmenAsync(
        Quelle quelle, MandantId mandant, Dictionary<KontoSchluessel, KontoId> konten, Bericht bericht, CancellationToken ct)
    {
        using var scope = dienste.CreateScope();
        scope.ServiceProvider.GetRequiredService<IMandantKontextSetzen>().Setzen(mandant, Verbindungen.System);
        var k = quelle.Kennung;
        Guid? Konto(int? id) => id is { } x && konten.TryGetValue(new(k, x), out var kontoId) ? kontoId.Wert : null;

        var rollen = await BenutzerrollenAsync(scope.ServiceProvider.GetRequiredService<RollenDbContext>(), quelle, Konto, bericht, ct);
        var gruppen = await OrganisationAsync(scope.ServiceProvider.GetRequiredService<OrganisationDb>(), quelle, Konto, bericht, ct);
        await AbwesenheitenAsync(scope.ServiceProvider.GetRequiredService<VerfuegbarkeitDbContext>(), quelle, mandant, Konto, bericht, ct);
        await EinsatzkonfigurationAsync(scope.ServiceProvider.GetRequiredService<KonfigurationDbContext>(), quelle, rollen, gruppen, bericht, ct);
    }

    private static async Task<Dictionary<int, Guid>> BenutzerrollenAsync(
        RollenDbContext db, Quelle quelle, Func<int?, Guid?> konto, Bericht bericht, CancellationToken ct)
    {
        var k = quelle.Kennung;
        var ergebnis = new Dictionary<int, Guid>();
        var namen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Benutzerrolle.SystemadministratorName };
        Benutzerrolle? admin = null;
        foreach (var php in quelle.Daten.Benutzerrollen)
        {
            if (php.IstAdmin)
            {
                admin ??= Benutzerrolle.Systemadministrator();
                ergebnis[php.Id] = admin.Id;
                continue;
            }

            var unbekannt = php.Rechte.Where(r => !Rechtekatalog.Schluessel.Contains(r) && !IstStartrecht(r)).ToList();
            if (unbekannt.Count > 0)
            {
                bericht.Hinweis(k, $"Rolle «{php.Name}»: Rechte ohne Gegenstück weggelassen: {string.Join(", ", unbekannt)}.");
            }

            var name = php.Name.Trim();
            for (var i = 2; !namen.Add(name); i++)
            {
                name = $"{php.Name.Trim()} ({i})";
            }

            var rolle = Benutzerrolle.Anlegen(name, php.Rechte.Where(Rechtekatalog.Schluessel.Contains), php.Vorausgewaehlt, Rechtekatalog.Schluessel);
            if (!rolle.IstErfolg)
            {
                bericht.Fehler(k, $"Rolle «{php.Name}»: {rolle.Fehler!.Beschreibung}");
                continue;
            }

            db.Rollen.Add(rolle.Wert);
            ergebnis[php.Id] = rolle.Wert.Id;
            bericht.Zaehlen(k, "Benutzerrollen");
        }

        // Die Systemadministration gibt es in jeder Organisation, auch wenn die Quelle keine kennt.
        admin ??= Benutzerrolle.Systemadministrator();
        db.Rollen.Add(admin);

        foreach (var (kontoPhp, rollePhp) in quelle.Daten.Zuweisungen.Distinct())
        {
            if (konto(kontoPhp) is { } kontoId && ergebnis.TryGetValue(rollePhp, out var rolleId))
            {
                db.Zuweisungen.Add(new Rollenzuweisung(new KontoId(kontoId), rolleId));
                bericht.Zaehlen(k, "Rollenzuweisungen");
            }
        }

        await db.SaveChangesAsync(ct);
        return ergebnis;
    }

    private static bool IstStartrecht(string recht) =>
        recht is "inc_start" or "ex_start" || recht.StartsWith("start_", StringComparison.Ordinal);

    private async Task<Dictionary<int, Guid>> OrganisationAsync(
        OrganisationDb db, Quelle quelle, Func<int?, Guid?> konto, Bericht bericht, CancellationToken ct)
    {
        var k = quelle.Kennung;
        var gruppen = new Dictionary<int, Guid>();
        foreach (var php in quelle.Daten.Gruppen.OrderBy(g => g.Pos))
        {
            var mitglieder = php.Mitglieder.Select(m => konto(m)).OfType<Guid>().Distinct().ToList();
            var farbe = Farbe(php.Farbe);
            var gruppe = Einsatzgruppe.Anlegen(php.Name, farbe, php.FarbeBeimNamen, mitglieder);
            if (!gruppe.IstErfolg)
            {
                bericht.Fehler(k, $"Gruppe «{php.Name}»: {gruppe.Fehler!.Beschreibung}");
                continue;
            }

            if (!php.Aktiv)
            {
                _ = gruppe.Wert.Aendern(php.Name, farbe, php.FarbeBeimNamen, aktiv: false, mitglieder);
            }

            db.Gruppen.Add(gruppe.Wert);
            gruppen[php.Id] = gruppe.Wert.Id;
            bericht.Zaehlen(k, "Einsatzgruppen");
        }

        List<Guid> Gruppen(IEnumerable<int> ids) => ids.Where(gruppen.ContainsKey).Select(id => gruppen[id]).Distinct().ToList();

        var faehigkeiten = new Dictionary<int, Faehigkeit>();
        foreach (var php in quelle.Daten.Faehigkeiten)
        {
            var pflichtGruppen = Gruppen(php.PflichtGruppen);
            var daten = new FaehigkeitDaten(
                php.Name, php.Kategorie, php.Beschreibung, php.Sortierung ?? 0,
                php.Gueltigkeit switch { "months" => GueltigkeitArt.Monate, "year" => GueltigkeitArt.Jahresende, _ => GueltigkeitArt.Unbegrenzt },
                php.Gueltigkeit is "months" or "year" ? Math.Max(php.Gueltigkeit == "year" ? 0 : 1, php.Wert) : 0,
                php.Vorwarnung, Gruppen(php.Gruppen),
                !php.Pflicht ? PflichtArt.Nein : pflichtGruppen.Count > 0 ? PflichtArt.Gruppen : PflichtArt.Alle,
                pflichtGruppen, php.Selbst);
            var faehigkeit = Faehigkeit.Anlegen(daten);
            if (!faehigkeit.IstErfolg)
            {
                bericht.Fehler(k, $"Fähigkeit «{php.Name}»: {faehigkeit.Fehler!.Beschreibung}");
                continue;
            }

            db.Faehigkeiten.Add(faehigkeit.Wert);
            faehigkeiten[php.Id] = faehigkeit.Wert;
            bericht.Zaehlen(k, "Fähigkeiten");
        }

        foreach (var php in quelle.Daten.Ausbildungen)
        {
            if (konto(php.KontoId) is not { } kontoId || !faehigkeiten.TryGetValue(php.FaehigkeitId, out var faehigkeit))
            {
                continue;
            }

            var datum = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(php.Datum).UtcDateTime);
            var eintrag = Ausbildungseintrag.Erfassen(kontoId, faehigkeit, datum, php.Bemerkung, konto(php.ErfasstVon) ?? kontoId, Jetzt);
            if (eintrag.IstErfolg)
            {
                db.Ausbildungen.Add(eintrag.Wert);
                bericht.Zaehlen(k, "Ausbildungseinträge");
            }
            else
            {
                bericht.Hinweis(k, $"Ausbildungseintrag nicht übernommen: {eintrag.Fehler!.Beschreibung}");
            }
        }

        // Einträge entstehen nur bei aktiven Fähigkeiten; inaktive darum erst danach ausschalten.
        foreach (var php in quelle.Daten.Faehigkeiten.Where(f => !f.Aktiv && faehigkeiten.ContainsKey(f.Id)))
        {
            faehigkeiten[php.Id].Deaktivieren();
        }

        var einstellungen = Organisationseinstellungen.Standard();
        var e = quelle.Daten.Einstellungen;
        var einheit = e.GetValueOrDefault("speed_unit") switch
        {
            "kmh" => Geschwindigkeitseinheit.KilometerProStunde,
            "both" or "beide" => Geschwindigkeitseinheit.Beide,
            "ms" => Geschwindigkeitseinheit.MeterProSekunde,
            _ => einstellungen.Geschwindigkeit,
        };
        var frist = int.TryParse(e.GetValueOrDefault("applog_days"), out var tage) ? Math.Clamp(tage, 1, 365) : einstellungen.ApplogFristTage;
        var sprache = e.GetValueOrDefault("lang") is "de" or "en" or "fr" or "it" ? e["lang"] : einstellungen.Vorgabesprache;
        _ = einstellungen.Aendern(sprache, einheit, frist);
        db.Einstellungen.Add(einstellungen);

        await db.SaveChangesAsync(ct);
        return gruppen;
    }

    private async Task AbwesenheitenAsync(
        VerfuegbarkeitDbContext db, Quelle quelle, MandantId mandant, Func<int?, Guid?> konto, Bericht bericht, CancellationToken ct)
    {
        foreach (var php in quelle.Daten.Abwesenheiten)
        {
            if (konto(php.KontoId) is not { } kontoId)
            {
                continue;
            }

            // Je Konto, wählbar (ADR 0017): Einträge aus einer Organisation gelten weiterhin nur dort.
            var abwesenheit = Abwesenheit.Erfassen(
                kontoId, konto(php.ErfasstVon) ?? kontoId, php.Art == "sus" ? AbwesenheitArt.Ausgesetzt : AbwesenheitArt.Abwesend,
                DateTimeOffset.FromUnixTimeSeconds(php.Von), php.Bis is { } bis ? DateTimeOffset.FromUnixTimeSeconds(bis) : null,
                php.Bemerkung, [mandant.Wert], Jetzt);
            if (abwesenheit.IstErfolg)
            {
                db.Abwesenheiten.Add(abwesenheit.Wert);
                bericht.Zaehlen(quelle.Kennung, "Abwesenheiten");
            }
            else
            {
                bericht.Hinweis(quelle.Kennung, $"Abwesenheit nicht übernommen: {abwesenheit.Fehler!.Beschreibung}");
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task EinsatzkonfigurationAsync(
        KonfigurationDbContext db, Quelle quelle, Dictionary<int, Guid> rollen, Dictionary<int, Guid> gruppen, Bericht bericht, CancellationToken ct)
    {
        var k = quelle.Kennung;
        var d = quelle.Daten;
        var e = d.Einstellungen;

        // Mit eigenen Einstellungen legt die Organisation beim ersten Zugriff keine Startwerte mehr an.
        var einstellungen = Einsatzeinstellungen.Standard();
        var ton = e.GetValueOrDefault("snd_default") is { Length: > 0 } t && Toene.IstGueltig(t) ? t : Toene.Vorgabe;
        _ = einstellungen.Aendern(ton, e.GetValueOrDefault("msg_no_role", "1") != "0", e.GetValueOrDefault("msg_read_all", "0") == "1");
        db.Einstellungen.Add(einstellungen);

        foreach (var (php, i) in d.Einrueckoptionen.Select((o, i) => (o, i)))
        {
            var option = Einrueckoption.Anlegen(php.Code, php.Name, Kategorie(php.Kategorie), php.Standort, php.Leitung, php.Zaehlt, i);
            if (!option.IstErfolg)
            {
                bericht.Fehler(k, $"Einrückoption «{php.Name}»: {option.Fehler!.Beschreibung}");
                continue;
            }

            if (!php.Aktiv)
            {
                _ = option.Wert.Aendern(php.Name, Kategorie(php.Kategorie), php.Standort, php.Leitung, php.Zaehlt, aktiv: false);
            }

            db.Einrueckoptionen.Add(option.Wert);
            bericht.Zaehlen(k, "Einrückoptionen");
        }

        var spezialrollen = new Dictionary<int, Guid>();
        foreach (var (php, i) in d.Spezialrollen.Select((r, i) => (r, i)))
        {
            var farbe = Farbe(php.Farbe);
            var rolle = Spezialrolle.Anlegen(php.Name, farbe, Kategorie(php.Kategorie), php.Leitung, php.Posten, php.Nachrichten, php.Funk, i);
            if (!rolle.IstErfolg)
            {
                bericht.Fehler(k, $"Spezialrolle «{php.Name}»: {rolle.Fehler!.Beschreibung}");
                continue;
            }

            if (!php.Aktiv)
            {
                _ = rolle.Wert.Aendern(php.Name, farbe, Kategorie(php.Kategorie), php.Leitung, php.Posten, php.Nachrichten, php.Funk, aktiv: false);
            }

            db.Spezialrollen.Add(rolle.Wert);
            spezialrollen[php.Id] = rolle.Wert.Id;
            bericht.Zaehlen(k, "Spezialrollen");
        }

        foreach (var php in d.Vorlagen)
        {
            Guid? rolle = php.RolleId is { } r && spezialrollen.TryGetValue(r, out var id) ? id : null;
            var vorlage = VorlageExterne.Anlegen(
                php.Name, php.Beschreibung, rolle, php.Kuerzel, php.Farbe is null ? null : Farbe(php.Farbe),
                php.Breite, php.Laenge, php.Aktiv);
            if (!vorlage.IstErfolg)
            {
                bericht.Fehler(k, $"Vorlage «{php.Name}»: {vorlage.Fehler!.Beschreibung}");
                continue;
            }

            db.Vorlagen.Add(vorlage.Wert);
            bericht.Zaehlen(k, "Vorlagen für Externe");
        }

        List<Guid> Gruppen(IEnumerable<int> ids) => ids.Where(gruppen.ContainsKey).Select(id => gruppen[id]).Distinct().ToList();

        foreach (var php in d.Einsatztypen.OrderBy(t => t.Pos))
        {
            var unbekannt = php.FunktionenAus.Where(f => !Funktionen.IstBekannt(f)).ToList();
            if (unbekannt.Count > 0)
            {
                bericht.Hinweis(k, $"Einsatztyp «{php.Name}»: unbekannte Funktionen weggelassen: {string.Join(", ", unbekannt)}.");
            }

            // Startrecht (inc_start, ex_start, start_<id>) wird zur Liste der Benutzerrollen, die es hatten.
            var startrollen = php.Recht is { Length: > 0 } recht
                ? d.Benutzerrollen.Where(r => !r.IstAdmin && r.Rechte.Contains(recht) && rollen.ContainsKey(r.Id)).Select(r => rollen[r.Id]).ToList()
                : [];
            var daten = new EinsatztypDaten(
                php.Name, Farbe(php.Farbe), Kategorie(php.Kategorie), Stufe(php.Alarm) ?? Alarmstufe.Normal,
                Stufe(php.StufeNachrichten), Stufe(php.StufeEnde), php.UebungKritisch, php.Aufzeichnung, php.Helikopter,
                php.Einzelpersonen, php.FuerAlle, php.Planungen,
                php.Bezug switch { 0 => Bezug.Kein, 2 => Bezug.Pflicht, _ => Bezug.Optional },
                php.Ton is { Length: > 0 } ton2 && Toene.IstGueltig(ton2) ? ton2 : null,
                php.FunktionenAus.Concat(FliessAus(d.Einstellungen, php)).Where(Funktionen.IstBekannt).Distinct().ToList(),
                Gruppen(php.GruppenAus), Gruppen(php.GruppenVorauswahl), startrollen, php.Aktiv);
            var typ = Einsatztyp.Anlegen(daten, php.Pos);
            if (!typ.IstErfolg)
            {
                bericht.Fehler(k, $"Einsatztyp «{php.Name}»: {typ.Fehler!.Beschreibung}");
                continue;
            }

            if (php.Geloescht)
            {
                typ.Wert.Loeschen();
            }

            db.Einsatztypen.Add(typ.Wert);
            bericht.Zaehlen(k, php.Geloescht ? "Einsatztypen (gelöscht)" : "Einsatztypen");
        }

        foreach (var schluessel in SpaeterEinstellungen.Where(e.ContainsKey))
        {
            bericht.Hinweis(k, $"Einstellung «{schluessel}» folgt mit Etappe 5 (Lage und Karte).");
        }

        await db.SaveChangesAsync(ct);
    }

    private static Kategorie Kategorie(int sek) => sek switch
    {
        1 => Einsatzkonfiguration.Domain.Kategorie.Sekundaer,
        2 => Einsatzkonfiguration.Domain.Kategorie.FreiesEreignis,
        _ => Einsatzkonfiguration.Domain.Kategorie.Primaer,
    };

    private static Alarmstufe? Stufe(string? php) => php switch
    {
        "crit" => Alarmstufe.Kritisch,
        "high" => Alarmstufe.Hoch,
        "normal" => Alarmstufe.Normal,
        "low" => Alarmstufe.Leise,
        "none" => Alarmstufe.Keine,
        _ => null,
    };

    /// <summary>PHP erlaubte auch <c>#rgb</c>; das neue System nur <c>#rrggbb</c>.</summary>
    internal static string Farbe(string? wert)
    {
        var w = wert?.Trim().ToLowerInvariant() ?? string.Empty;
        if (w.Length == 4 && w[0] == '#')
        {
            w = $"#{w[1]}{w[1]}{w[2]}{w[2]}{w[3]}{w[3]}";
        }

        return w.Length == 7 && w[0] == '#' && w.Skip(1).All(Uri.IsHexDigit) ? w : Ersatzfarbe;
    }

    /// <summary>
    /// Fliessgeschwindigkeit je Einsatztyp (Einstellung <c>flow</c>, <c>kinds.{id}.show/note</c>): «anzeigen» aus = Funktion «flow» aus,
    /// «melden» aus = «flownote» aus; ohne Eintrag melden Übungstypen (mit Planungen) nicht.
    /// </summary>
    internal static IEnumerable<string> FliessAus(IReadOnlyDictionary<string, string> einstellungen, PhpEinsatztyp typ)
    {
        System.Text.Json.JsonElement? eintrag = null;
        if (einstellungen.TryGetValue("flow", out var json) && json.Length > 0)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("kinds", out var kinds) && kinds.ValueKind == System.Text.Json.JsonValueKind.Object
                    && kinds.TryGetProperty(typ.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), out var k)
                    && k.ValueKind == System.Text.Json.JsonValueKind.Object)
                {
                    eintrag = k.Clone();
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // ungültige Einstellung: Standard
            }
        }

        static bool? Wert(System.Text.Json.JsonElement? e, string name) =>
            e is { } x && x.TryGetProperty(name, out var v) ? v.ValueKind switch
            {
                System.Text.Json.JsonValueKind.True => true,
                System.Text.Json.JsonValueKind.False => false,
                System.Text.Json.JsonValueKind.Number => v.GetDouble() != 0,
                _ => null,
            } : null;

        if (Wert(eintrag, "show") == false)
        {
            yield return "flow";
        }

        if ((Wert(eintrag, "note") ?? !typ.Planungen) == false)
        {
            yield return "flownote";
        }
    }
}
