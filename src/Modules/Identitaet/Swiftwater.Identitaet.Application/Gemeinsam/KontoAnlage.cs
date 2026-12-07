using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Gemeinsam;

/// <summary>Legt ein neues Konto mit vorläufigem Passwort an (Wechsel beim ersten Anmelden, KO-03).</summary>
public sealed class KontoAnlage(IKatalogSpeicher katalog, IPasswortHasher hasher, TimeProvider zeit)
{
    public DateTimeOffset Jetzt => zeit.GetUtcNow();

    public async Task<Result<Konto>> AnlegenAsync(
        string? anmeldename,
        string? name,
        string? email,
        string? passwort,
        Passwortregeln regeln,
        CancellationToken ct,
        bool wechselNoetig = true)
    {
        ArgumentNullException.ThrowIfNull(regeln);
        // Ohne Name gilt der Anmeldename; die Person kann ihn später ergänzen.
        var angelegt = Konto.Anlegen(anmeldename, string.IsNullOrWhiteSpace(name) ? anmeldename : name, email, Jetzt);
        if (!angelegt.IstErfolg)
        {
            return angelegt.Fehler;
        }

        var konto = angelegt.Wert;
        if (await katalog.AnmeldenameVergebenAsync(konto.Anmeldename, ct)
            || await katalog.EmailVergebenAsync(konto.Anmeldename, ct))
        {
            return Fehler.Konflikt("konto.anmeldename_vergeben", "Dieser Anmeldename ist bereits vergeben.");
        }

        if (konto.Email is { } adresse && (await katalog.EmailVergebenAsync(adresse, ct) || await katalog.AnmeldenameVergebenAsync(adresse, ct)))
        {
            return Fehler.Konflikt("konto.email_vergeben", "Diese E-Mail-Adresse gehört bereits zu einem anderen Konto.");
        }

        var regelnOk = regeln.Pruefen(passwort, konto.Anmeldename);
        if (!regelnOk.IstErfolg)
        {
            return regelnOk.Fehler;
        }

        konto.PasswortSetzen(hasher.Hashen(passwort!), wechselNoetig, Jetzt);
        katalog.Hinzufuegen(konto);
        return konto;
    }
}
