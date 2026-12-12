namespace Swiftwater.Api.IntegrationTests;

/// <summary>RB-08: Nach einem Update lädt der Browser keinen Mischstand.</summary>
public sealed class ZwischenspeicherTests
{
    [Theory]
    [InlineData("main-ABCD1234.js", true)]
    [InlineData("chunk-Z9Y8X7W6.js", true)]
    [InlineData("styles-QWERTY12.css", true)]
    [InlineData("index.html", false)]
    [InlineData("config.json", false)]
    [InlineData("de.json", false)]
    [InlineData("einsatz.md", false)]
    [InlineData("sw.js", false)]
    [InlineData("manifest.webmanifest", false)]
    public void Nur_Dateien_mit_Hash_bleiben_lange(string datei, bool lange)
    {
        var wert = Zwischenspeicher.Fuer(datei);
        Assert.Equal(lange, wert.Contains("immutable", StringComparison.Ordinal));
        if (!lange)
        {
            Assert.Equal("no-cache", wert);
        }
    }
}
