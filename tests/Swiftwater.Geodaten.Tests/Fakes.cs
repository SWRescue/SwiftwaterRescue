using Swiftwater.Geodaten.Application;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Tests;

internal sealed class SpeicherFake : IGeodatenSpeicher
{
    public Geodateneinstellungen Einstellungen { get; } = Geodateneinstellungen.Standard();

    public Dictionary<string, Netzeintrag> Netze { get; } = [];

    public Dictionary<string, Objektkachel> Kacheln { get; } = [];

    public List<(string Adresse, Herkunft Herkunft, bool Ok)> Gezaehlt { get; } = [];

    public Task<Geodateneinstellungen> EinstellungenAsync(CancellationToken ct) => Task.FromResult(Einstellungen);

    public Task<Netzeintrag?> NetzAsync(string schluessel, CancellationToken ct) => Task.FromResult(Netze.GetValueOrDefault(schluessel));

    public void Hinzufuegen(Netzeintrag eintrag) => Netze[eintrag.Id] = eintrag;

    public Task<Objektkachel?> KachelAsync(int x, int y, CancellationToken ct) => Task.FromResult(Kacheln.GetValueOrDefault(Objektkachel.Schluessel(x, y)));

    public void Hinzufuegen(Objektkachel kachel) => Kacheln[kachel.Id] = kachel;

    public Task<IReadOnlyList<Quellenstatistik>> StatistikenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Quellenstatistik>>([]);

    public Task ZaehlenAsync(string adresse, Herkunft herkunft, bool ok, double ms, string? fehler, CancellationToken ct)
    {
        Gezaehlt.Add((adresse, herkunft, ok));
        return Task.CompletedTask;
    }

    public Task StatistikLoeschenAsync(CancellationToken ct) => Task.CompletedTask;

    public Task AufraeumenAsync(DateTimeOffset netzeVor, DateTimeOffset kachelnVor, CancellationToken ct) => Task.CompletedTask;

    public Task SpeichernAsync(CancellationToken ct) => Task.CompletedTask;
}

internal sealed class OverpassFake : IOverpass
{
    public bool Antwortet { get; set; } = true;

    public int Aufrufe { get; private set; }

    public Task<IReadOnlyList<OsmElement>> AbfragenAsync(string server, string abfrage, CancellationToken ct)
    {
        Aufrufe++;
        return Antwortet
            ? Task.FromResult<IReadOnlyList<OsmElement>>(
                [new OsmElement("way", 7, new Dictionary<string, string> { ["waterway"] = "river", ["name"] = "Aare" }, null, [new(46.95, 7.44), new(46.96, 7.45)])])
            : throw new QuellenException("Zeitüberschreitung");
    }
}

internal sealed class AnfragenFake : IGeraeteanfragen
{
    private readonly HashSet<(Guid, string)> _offen = [];

    public void Merken(Guid kontoId, string schluessel) => _offen.Add((kontoId, schluessel));

    public bool Einloesen(Guid kontoId, string schluessel) => _offen.Remove((kontoId, schluessel));
}

internal sealed class LogFake : IApplikationslog
{
    public List<string> Eintraege { get; } = [];

    public Task SchreibenAsync(Logstufe stufe, string bereich, string text, Guid? kontoId, CancellationToken ct)
    {
        Eintraege.Add(text);
        return Task.CompletedTask;
    }
}

internal static class Wege
{
    public static GewaesserwegDto Weg(double breite, double laenge) =>
        new(1, [1, 2], [[breite, laenge], [breite + 0.001, laenge]], "river", "Aare");
}
