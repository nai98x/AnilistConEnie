using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Challenges;

public class ChallengeBadgesTests
{
    private static ChallengeBadge B(string nombre) => new() { Nombre = nombre, Url = $"https://img/{nombre}.png" };

    [Fact]
    public void PuedeGuardar_BelowMax_ReturnsTrue()
    {
        Assert.True(ChallengeBadges.PuedeGuardar([B("a")], "b", 2));
    }

    [Fact]
    public void PuedeGuardar_NewNameAtMax_ReturnsFalse()
    {
        Assert.False(ChallengeBadges.PuedeGuardar([B("a"), B("b")], "c", 2));
    }

    [Fact]
    public void PuedeGuardar_ExistingNameAtMax_ReturnsTrue()
    {
        Assert.True(ChallengeBadges.PuedeGuardar([B("a"), B("b")], "b", 2));
    }

    [Fact]
    public void PuedeGuardar_NameDiffersOnlyInCase_CountsAsNew()
    {
        Assert.False(ChallengeBadges.PuedeGuardar([B("oro")], "Oro", 1));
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

        Assert.Equal(["a", "c"], ChallengeBadges.Elegidos(badges, ["2", "0"]).Select(x => x.Nombre));
    }

    [Fact]
    public void Elegidos_RepeatedIndex_ReturnsItOnce()
    {
        List<ChallengeBadge> badges = [B("a"), B("b")];

        Assert.Equal(["b"], ChallengeBadges.Elegidos(badges, ["1", "1"]).Select(x => x.Nombre));
    }

    [Fact]
    public void Elegidos_InvalidIndices_AreIgnored()
    {
        List<ChallengeBadge> badges = [B("a"), B("b")];

        Assert.Equal(["a"], ChallengeBadges.Elegidos(badges, ["x", "-1", "2", "0"]).Select(x => x.Nombre));
    }

    [Fact]
    public void Elegidos_NoIndices_ReturnsEmpty()
    {
        Assert.Empty(ChallengeBadges.Elegidos([B("a")], []));
    }
}
