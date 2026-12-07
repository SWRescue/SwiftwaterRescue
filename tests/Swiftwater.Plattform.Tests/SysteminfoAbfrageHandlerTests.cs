using Microsoft.Extensions.Time.Testing;
using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Application.Systeminfo.Abfragen;

namespace Swiftwater.Plattform.Tests;

public sealed class SysteminfoAbfrageHandlerTests
{
    private sealed class FesteBuildInfo : IBuildInfo
    {
        public string Version => "1.2.3";

        public string Umgebung => "Test";
    }

    [Fact]
    public async Task Liefert_Version_Umgebung_Zeit_und_Sprachen()
    {
        var jetzt = new DateTimeOffset(2026, 12, 7, 8, 30, 0, TimeSpan.Zero);
        var handler = new SysteminfoAbfrageHandler(new FesteBuildInfo(), new FakeTimeProvider(jetzt));

        var ergebnis = await handler.Handle(new SysteminfoAbfrage(), TestContext.Current.CancellationToken);

        Assert.True(ergebnis.IstErfolg);
        var info = ergebnis.Wert;
        Assert.Equal("Swiftwater Rescue", info.Name);
        Assert.Equal("1.2.3", info.Version);
        Assert.Equal("Test", info.Umgebung);
        Assert.Equal(jetzt, info.Serverzeit);
        Assert.Equal(["de", "en", "fr", "it"], info.Sprachen);
    }
}
