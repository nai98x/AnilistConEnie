using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Challenges;

public class ChallengeBadgesTests
{
    private static ChallengeBadge B(string nombre) => new() { Url = $"https://img/{nombre}.png" };

    private static ChallengeBadge B(long id) => new() { Id = id, Url = $"https://img/{id}.png" };

    private static UsuarioBadge Asignado(string challenge, long badgeId, int total) =>
        new() { Challenge = challenge, BadgeId = badgeId, Total = total };

    private static UsuarioChallenge Completado(string challenge) => new() { Challenge = new Challenge { Nombre = challenge }, Completados = 1 };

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

    [Fact]
    public void DelUsuario_SomeAssigned_ReturnsThemInOriginalOrder()
    {
        List<ChallengeBadge> resultado = ChallengeBadges.DelUsuario([B(1), B(2), B(3)], [Asignado("a", 3, 3), Asignado("a", 1, 3)]);

        Assert.Equal([1, 3], resultado.Select(x => x.Id));
    }

    [Fact]
    public void DelUsuario_BadgesOfOtherChallenges_AreIgnored()
    {
        Assert.Empty(ChallengeBadges.DelUsuario([B(1), B(2)], [Asignado("otro", 9, 2)]));
    }

    [Fact]
    public void Editables_SingleBadgeAlreadyAssigned_IsExcluded()
    {
        List<string> resultado = ChallengeBadges.Editables(
            [Completado("unico"), Completado("varios")], [Asignado("unico", 1, 1), Asignado("varios", 2, 3)]);

        Assert.Equal(["varios"], resultado);
    }

    [Fact]
    public void Editables_CompletedWithoutBadges_IsIncluded()
    {
        Assert.Equal(["a"], ChallengeBadges.Editables([Completado("a")], []));
    }

    [Fact]
    public void Editables_NothingCompleted_ReturnsEmpty()
    {
        Assert.Empty(ChallengeBadges.Editables([], []));
    }

    [Fact]
    public void PuedeConfirmarse_NothingChosen_ReturnsFalse()
    {
        Assert.False(ChallengeBadges.PuedeConfirmarse([], [B(1)]));
    }

    [Fact]
    public void PuedeConfirmarse_SameAsCurrent_ReturnsFalse()
    {
        Assert.False(ChallengeBadges.PuedeConfirmarse([B(1), B(2)], [B(2), B(1)]));
    }

    [Fact]
    public void PuedeConfirmarse_DifferentFromCurrent_ReturnsTrue()
    {
        Assert.True(ChallengeBadges.PuedeConfirmarse([B(1)], [B(1), B(2)]));
    }

    [Fact]
    public void PuedeConfirmarse_ChosenWithoutPrevious_ReturnsTrue()
    {
        Assert.True(ChallengeBadges.PuedeConfirmarse([B(1)], []));
    }

    [Fact]
    public void Etiquetas_SubsetOutOfOrder_JoinsInOriginalOrder()
    {
        Assert.Equal("Badge 1, Badge 3", ChallengeBadges.Etiquetas([B(10), B(20), B(30)], [B(30), B(10)]));
    }

    [Fact]
    public void Etiquetas_NothingChosen_ReturnsPlaceholder()
    {
        Assert.Equal("(ninguno)", ChallengeBadges.Etiquetas([B(10)], []));
    }
}
