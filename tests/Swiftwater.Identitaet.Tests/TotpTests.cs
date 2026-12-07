using System.Text;
using Swiftwater.Identitaet.Application.Gemeinsam;

namespace Swiftwater.Identitaet.Tests;

public sealed class TotpTests
{
    // RFC 6238, Anhang B (SHA-1): Schlüssel «12345678901234567890», Zeit 59 s → 94287082, sechsstellig 287082
    private static readonly byte[] RfcSchluessel = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(2000000000, "279037")]
    public void Code_entspricht_den_Testwerten_aus_RFC_6238(long sekunden, string erwartet)
    {
        Assert.Equal(erwartet, Totp.Code(RfcSchluessel, Totp.Schritt(DateTimeOffset.FromUnixTimeSeconds(sekunden))));
    }

    [Fact]
    public void Base32_hin_und_zurueck()
    {
        var schluessel = Totp.NeuerSchluessel();

        Assert.Equal(schluessel, Totp.Base32(Totp.AusBase32(Totp.Lesbar(schluessel))));
    }

    [Fact]
    public void Pruefen_erlaubt_einen_Schritt_Abweichung_und_nennt_den_Schritt()
    {
        var schluessel = Totp.NeuerSchluessel();
        var jetzt = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var vorher = Totp.Code(Totp.AusBase32(schluessel), Totp.Schritt(jetzt) - 1);
        var zuAlt = Totp.Code(Totp.AusBase32(schluessel), Totp.Schritt(jetzt) - 3);

        Assert.Equal(Totp.Schritt(jetzt) - 1, Totp.Pruefen(schluessel, vorher, jetzt));
        Assert.Null(Totp.Pruefen(schluessel, zuAlt, jetzt));
        Assert.Null(Totp.Pruefen(schluessel, "abc", jetzt));
    }

    [Fact]
    public void Wiederherstellungscodes_sind_zehn_verschiedene_mit_Hash()
    {
        var (codes, hashes) = Wiederherstellungscodes.Erzeugen();

        Assert.Equal(10, codes.Count);
        Assert.Equal(10, codes.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(10, hashes.Count);
        Assert.DoesNotContain(codes[0], hashes);
    }
}
