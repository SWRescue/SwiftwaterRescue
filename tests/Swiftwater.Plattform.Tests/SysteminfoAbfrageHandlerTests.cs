using Microsoft.Extensions.Time.Testing;
using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Application.Systeminfo.Abfragen;

namespace Swiftwater.Plattform.Tests;

public sealed class SysteminfoAbfrageHandlerTests
{
    private sealed class FesteBuildInfo(string umgebung = "Test") : IBuildInfo
    {
        public string Version => "1.2.3";

        public string Build => "1.2.3+4.abc1234";

        public string Umgebung => umgebung;

        public string Kennung => "k1";
    }

    private static readonly DateTimeOffset Jetzt = new(2026, 12, 7, 8, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Liefert_Version_Kennung_Zeit_und_Sprachen_ohne_Stand()
    {
        var handler = new SysteminfoAbfrageHandler(new FesteBuildInfo(), new FakeTimeProvider(Jetzt));

        var ergebnis = await handler.Handle(new SysteminfoAbfrage(), TestContext.Current.CancellationToken);

        Assert.True(ergebnis.IstErfolg);
        var info = ergebnis.Wert;
        Assert.Equal("Swiftwater Rescue", info.Name);
        Assert.Equal("1.2.3", info.Version);
        Assert.Equal("k1", info.Kennung);
        Assert.Equal(1, info.ApiStufe);
        Assert.Null(info.Stand);
        Assert.Equal(Jetzt, info.Serverzeit);
        Assert.Equal(["de", "en", "fr", "it"], info.Sprachen);
    }

    [Fact]
    public async Task Angemeldet_im_Testsystem_mit_Stand_in_der_Produktion_ohne()
    {
        var ct = TestContext.Current.CancellationToken;
        var test = await new SysteminfoAbfrageHandler(new FesteBuildInfo(), new FakeTimeProvider(Jetzt))
            .Handle(new SysteminfoAbfrage(true), ct);
        var prod = await new SysteminfoAbfrageHandler(new FesteBuildInfo("Production"), new FakeTimeProvider(Jetzt))
            .Handle(new SysteminfoAbfrage(true), ct);

        Assert.Equal("1.2.3+4.abc1234 · Test", test.Wert.Stand);
        Assert.Null(prod.Wert.Stand);
    }
}
