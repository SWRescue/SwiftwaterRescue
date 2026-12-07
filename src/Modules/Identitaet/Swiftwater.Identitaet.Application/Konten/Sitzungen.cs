using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Konten;

/// <summary>Neuer Zugriffstoken; der Erneuerungstoken wird dabei ersetzt.</summary>
public sealed record ErneuernBefehl(string Erneuerungstoken);

public sealed class ErneuernHandler(IKatalogSpeicher speicher, KontoDienste dienste) : IHandler<ErneuernBefehl, TokenDto>
{
    public static readonly Fehler Ungueltig =
        Fehler.NichtAngemeldet("sitzung.ungueltig", "Die Anmeldung ist abgelaufen. Bitte neu anmelden.");

    public static readonly Fehler BereitsErneuert =
        Fehler.Konflikt("sitzung.bereits_erneuert", "Die Anmeldung wurde eben erneuert; den neusten Token verwenden.");

    public async Task<Result<TokenDto>> Handle(ErneuernBefehl anfrage, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(anfrage.Erneuerungstoken))
        {
            return Ungueltig;
        }

        var hash = Geheimnisse.Hash(anfrage.Erneuerungstoken);
        var sitzung = await speicher.SitzungNachTokenAsync(hash, ct);
        var jetzt = dienste.Jetzt;
        if (sitzung is null || !sitzung.IstGueltig(jetzt))
        {
            return Ungueltig;
        }

        if (!sitzung.TokenHash.AsSpan().SequenceEqual(hash))
        {
            // Ein bereits ersetzter Token: kurz danach ein paralleler Aufruf, später vermutlich gestohlen.
            if (sitzung.InGnadenfrist(jetzt))
            {
                return BereitsErneuert;
            }

            sitzung.Beenden(jetzt);
            await speicher.SpeichernAsync(ct);
            return Ungueltig;
        }

        var konto = await speicher.KontoAsync(sitzung.KontoId, ct);
        if (konto is not { Aktiv: true })
        {
            sitzung.Beenden(jetzt);
            await speicher.SpeichernAsync(ct);
            return Ungueltig;
        }

        var neu = Geheimnisse.NeuerToken();
        sitzung.Erneuern(Geheimnisse.Hash(neu), jetzt);
        await speicher.SpeichernAsync(ct);
        return dienste.Token(konto.Id, sitzung, neu);
    }
}

/// <summary>Meldet die Sitzung auch auf dem Server ab (KO-07).</summary>
public sealed record AbmeldenBefehl(Guid SitzungId);

public sealed class AbmeldenHandler(IKatalogSpeicher speicher, TimeProvider zeit) : IHandler<AbmeldenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(AbmeldenBefehl anfrage, CancellationToken ct)
    {
        var sitzung = await speicher.SitzungAsync(anfrage.SitzungId, ct);
        if (sitzung is not null)
        {
            sitzung.Beenden(zeit.GetUtcNow());
            await speicher.SpeichernAsync(ct);
        }

        return Erledigt.Wert;
    }
}
