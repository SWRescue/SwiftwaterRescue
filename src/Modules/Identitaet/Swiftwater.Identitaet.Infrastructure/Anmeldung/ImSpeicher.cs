using Microsoft.Extensions.Caching.Memory;
using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;

namespace Swiftwater.Identitaet.Infrastructure.Anmeldung;

/// <summary>
/// Anmeldevorgänge zwischen Passwort und zweitem Faktor; im Arbeitsspeicher, da kurzlebig.
/// Bei mehreren Instanzen ohne Sitzungsbindung muss der Code bei derselben Instanz ankommen (ADR 0016).
/// </summary>
internal sealed class Anmeldevorgaenge(IMemoryCache cache) : IAnmeldevorgaenge
{
    private static readonly TimeSpan Dauer = TimeSpan.FromMinutes(5);

    public string Beginnen(Anmeldevorgang vorgang)
    {
        var kennung = Geheimnisse.NeuerToken();
        cache.Set(Schluessel(kennung), vorgang, Dauer);
        return kennung;
    }

    public Anmeldevorgang? Lesen(string kennung) =>
        cache.TryGetValue(Schluessel(kennung), out Anmeldevorgang? vorgang) ? vorgang : null;

    public void Beenden(string kennung) => cache.Remove(Schluessel(kennung));

    private static string Schluessel(string kennung) => "anmeldevorgang:" + kennung;
}

/// <summary>KO-12: höchstens 30 Fehlversuche je IP-Adresse innert 15 Minuten (Fenster ab dem ersten Fehlversuch).</summary>
internal sealed class Anmeldebremse(IMemoryCache cache, TimeProvider zeit) : IAnmeldebremse
{
    public const int MaxFehlversuche = 30;
    private static readonly TimeSpan Fenster = TimeSpan.FromMinutes(15);
    private readonly Lock _sperre = new();

    public bool IstGesperrt(string? ip) =>
        ip is not null && cache.TryGetValue(Schluessel(ip), out Zaehler? zaehler) && zaehler!.Anzahl >= MaxFehlversuche;

    public void Fehlversuch(string? ip)
    {
        if (ip is null)
        {
            return;
        }

        lock (_sperre)
        {
            if (cache.TryGetValue(Schluessel(ip), out Zaehler? zaehler))
            {
                zaehler!.Anzahl++;
                return;
            }

            cache.Set(Schluessel(ip), new Zaehler { Anzahl = 1 }, zeit.GetUtcNow() + Fenster);
        }
    }

    private static string Schluessel(string ip) => "anmeldebremse:" + ip;

    private sealed class Zaehler
    {
        public int Anzahl { get; set; }
    }
}
