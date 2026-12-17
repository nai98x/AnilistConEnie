using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Challenges;

public class ChallengeBadgesTests
{
    private static ChallengeBadge B(string nombre) => new() { Url = $"https://img/{nombre}.png" };

    [Fact]
    public void AlcanzoMaximo_BelowMax_ReturnsFalse()
    {
        Assert.False(ChallengeBadges.AlcanzoMaximo([B("a")], 2));
    }

    [Fact]
    public void AlcanzoMaximo_AtMax_ReturnsTrue()
    {
        Assert.True(ChallengeBadges.AlcanzoMaximo([B("a"), B("b")], 2));
    }

    [Fact]
    public void EstaCargado_SameUrl_ReturnsTrue()
    {
        Assert.True(ChallengeBadges.EstaCargado([B("a"), B("b")], "https://img/b.png"));
    }

    [Fact]
    public void EstaCargado_OtherUrl_ReturnsFalse()
    {
        Assert.False(ChallengeBadges.EstaCargado([B("a")], "https://img/c.png"));
    }

    [Fact]
    public void Etiqueta_FirstIndex_IsOneBased()
    {
        Assert.Equal("Badge 1", ChallengeBadges.Etiqueta(0));
    }

    [Fact]
    public void RequiereEleccion_NoBadges_ReturnsFalse()
    {
        Assert.False(ChallengeBadges.RequiereEleccion([]));
    }

    [Fact]
    public void RequiereEleccion_SingleBadge_ReturnsFalse()
    {
        Assert.False(ChallengeBadges.RequiereEleccion([B("a")]));
    }

    [Fact]
    public void RequiereEleccion_SeveralBadges_ReturnsTrue()
    {
        Assert.True(ChallengeBadges.RequiereEleccion([B("a"), B("b")]));
    }

    [Fact]
    public void Elegidos_SubsetOutOfOrder_ReturnsInOriginalOrder()
    {
        List<ChallengeBadge> badges = [B("a"), B("b"), B("c")];

        Assert.Equal(["https://img/a.png", "https://img/c.png"], ChallengeBadges.Elegidos(badges, ["2", "0"]).Select(x => x.Url));
    }

    [Fact]
    public void Elegidos_RepeatedIndex_ReturnsItOnce()
    {
        List<ChallengeBadge> badges = [B("a"), B("b")];

        Assert.Equal(["https://img/b.png"], ChallengeBadges.Elegidos(badges, ["1", "1"]).Select(x => x.Url));
    }

    [Fact]
    public void Elegidos_InvalidIndices_AreIgnored()
    {
        List<ChallengeBadge> badges = [B("a"), B("b")];

        Assert.Equal(["https://img/a.png"], ChallengeBadges.Elegidos(badges, ["x", "-1", "2", "0"]).Select(x => x.Url));
    }

    [Fact]
    public void Elegidos_NoIndices_ReturnsEmpty()
    {
        Assert.Empty(ChallengeBadges.Elegidos([B("a")], []));
    }
}
