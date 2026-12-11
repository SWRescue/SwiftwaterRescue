using Microsoft.Extensions.Time.Testing;
using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Application.Mandanten.Anlegen;
using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Tests;

public sealed class MandantAnlegenHandlerTests
{
    private readonly SpeicherImSpeicher _speicher = new();
    private readonly MandantAnlegenHandler _handler;

    public MandantAnlegenHandlerTests() =>
        _handler = new MandantAnlegenHandler(_speicher, new FakeTimeProvider(new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero)));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Legt_den_Mandanten_an_und_speichert()
    {
        var ergebnis = await _handler.Handle(new MandantAnlegenBefehl("SG-Bern", "Rettungsgruppe Bern"), Ct);

        Assert.True(ergebnis.IstErfolg);
        Assert.Equal("sg-bern", ergebnis.Wert.Kennung);
        Assert.True(ergebnis.Wert.Aktiv);
        Assert.Single(_speicher.Mandanten);
        Assert.Equal(1, _speicher.Gespeichert);
    }

    [Fact]
    public async Task Vergebene_Kennung_ergibt_Konflikt()
    {
        await _handler.Handle(new MandantAnlegenBefehl("sg-bern", "Bern"), Ct);

        var ergebnis = await _handler.Handle(new MandantAnlegenBefehl("SG-BERN", "Bern 2"), Ct);

        Assert.Equal(FehlerArt.Konflikt, ergebnis.Fehler?.Art);
        Assert.Single(_speicher.Mandanten);
    }

    [Fact]
    public async Task Ungueltige_Kennung_wird_nicht_gespeichert()
    {
        var ergebnis = await _handler.Handle(new MandantAnlegenBefehl("api", "Plattform"), Ct);

        Assert.Equal(FehlerArt.Validierung, ergebnis.Fehler?.Art);
        Assert.Equal(0, _speicher.Gespeichert);
    }

    private sealed class SpeicherImSpeicher : IMandantenSpeicher
    {
        public List<Mandant> Mandanten { get; } = [];

        public int Gespeichert { get; private set; }

        public Task<Mandant?> NachKennungAsync(MandantKennung kennung, CancellationToken ct) =>
            Task.FromResult(Mandanten.SingleOrDefault(m => m.Kennung == kennung));

        public Task<Mandant?> NachIdAsync(MandantId id, CancellationToken ct) =>
            Task.FromResult(Mandanten.SingleOrDefault(m => m.Id == id));

        public Task<bool> KennungVergebenAsync(MandantKennung kennung, CancellationToken ct) =>
            Task.FromResult(Mandanten.Any(m => m.Kennung == kennung));

        public Task<IReadOnlyList<Mandant>> AlleAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Mandant>>(Mandanten);

        public void Hinzufuegen(Mandant mandant) => Mandanten.Add(mandant);

        public Task SpeichernAsync(CancellationToken ct)
        {
            Gespeichert++;
            return Task.CompletedTask;
        }
    }
}
