using AnilistConEnie.Application.Challenges;

namespace AnilistConEnie.Application.Tests.Challenges;

public class BadgeClaveTests
{
    private const string UrlBase = "https://badges.example.dev";

    [Theory]
    [InlineData("Naiara", "naiara_")]
    [InlineData("  Challenge de Otoño: ¡Acción! 2026 ", "challenge-de-otono-accion-2026_")]
    [InlineData("a_b/../c", "a-b-c_")]
    [InlineData("アニメ", "challenge_")]
    [InlineData("", "challenge_")]
    public void Prefijo_EachName_ReturnsUrlSafePrefix(string nombre, string esperado)
    {
        Assert.Equal(esperado, BadgeClave.Prefijo(nombre));
    }

    [Fact]
    public void Prefijo_LongName_IsTruncated()
    {
        Assert.Equal(new string('a', 60) + "_", BadgeClave.Prefijo(new string('a', 100)));
    }

    [Fact]
    public void Nueva_NoneUsed_StartsAtOne()
    {
        Assert.Equal("naiara_1.png", BadgeClave.Nueva("naiara_", "png", []));
    }

    [Fact]
    public void Nueva_GapsAndOtherExtensions_ContinuesAfterTheHighest()
    {
        Assert.Equal("naiara_11.webp", BadgeClave.Nueva("naiara_", "webp", ["naiara_1.png", "naiara_10.gif", "naiara_2.jpg"]));
    }

    [Fact]
    public void Nueva_KeysOfOtherChallengesOrWithoutNumber_AreIgnored()
    {
        Assert.Equal("naiara_1.png", BadgeClave.Nueva("naiara_", "png", ["naiara-2_7.png", "naiara_x.png", "otro_3.png"]));
    }

    [Fact]
    public void Url_BaseWithTrailingSlash_DoesNotDuplicateIt()
    {
        Assert.Equal($"{UrlBase}/naiara_1.png", BadgeClave.Url($"{UrlBase}/", "naiara_1.png"));
    }

    [Theory]
    [InlineData("https://badges.example.dev/naiara_1.png", "naiara_1.png")]
    [InlineData("https://i.imgur.com/a.png", null)]
    [InlineData("https://badges.example.dev.otro.com/a.png", null)]
    [InlineData("https://badges.example.dev/", null)]
    [InlineData(null, null)]
    public void DesdeUrl_EachUrl_ReturnsKeyOnlyForOwnLinks(string? url, string? esperado)
    {
        Assert.Equal(esperado, BadgeClave.DesdeUrl(UrlBase, url));
    }
}
