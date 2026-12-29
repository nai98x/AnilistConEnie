using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Challenges;

public class BadgesUsuarioTests
{
    private static readonly List<ChallengeCategoria> Categorias =
    [
        new() { Id = 10, Nombre = "Temáticos", Orden = 2 },
        new() { Id = 20, Nombre = "Staff Picks", Orden = 1 }
    ];

    private static UsuarioBadge B(string challenge, long categoria, int actividad, int numero = 1, string url = "u") => new()
    {
        Challenge = challenge,
        CategoriaId = categoria,
        Link = $"https://anilist.co/activity/{actividad}",
        Url = url,
        Numero = numero,
        Total = 1
    };

    [Fact]
    public void PorCategoria_MixedBadges_GroupsInCategoryOrderThenPostDateThenNumber()
    {
        List<GrupoBadges> grupos = BadgesUsuario.PorCategoria(
            [B("tema", 10, 1), B("2022", 20, 50, 2), B("2023", 20, 90), B("2022", 20, 50, 1)], Categorias);

        Assert.Equal(["Staff Picks", "Temáticos"], grupos.Select(g => g.Categoria));
        Assert.Equal([("2022", 1), ("2022", 2), ("2023", 1)], grupos[0].Badges.Select(b => (b.Challenge, b.Numero)));
    }

    [Fact]
    public void PorCategoria_UnknownCategory_GoesLastAsUncategorized()
    {
        List<GrupoBadges> grupos = BadgesUsuario.PorCategoria([B("x", 99, 1), B("y", 10, 2)], Categorias);

        Assert.Equal(["Temáticos", ChallengeListado.SinCategoria], grupos.Select(g => g.Categoria));
    }

    [Fact]
    public void MiniaturaPorChallenge_UserHasBadges_UsesUsersLowestNumberedBadge()
    {
        Dictionary<string, string> miniaturas = BadgesUsuario.MiniaturaPorChallenge(
            [B("c", 10, 1, numero: 3, url: "tres"), B("c", 10, 1, numero: 2, url: "dos")],
            [new ChallengeBadgePrincipal { Challenge = "c", Url = "uno" }]);

        Assert.Equal("dos", miniaturas["c"]);
    }

    [Fact]
    public void MiniaturaPorChallenge_UserHasNoBadges_UsesChallengesFirstBadge()
    {
        Dictionary<string, string> miniaturas = BadgesUsuario.MiniaturaPorChallenge(
            [], [new ChallengeBadgePrincipal { Challenge = "c", Url = "uno" }]);

        Assert.Equal("uno", miniaturas["c"]);
    }

    [Fact]
    public void MiniaturaPorChallenge_ChallengeWithoutBadges_IsMissing()
    {
        Assert.False(BadgesUsuario.MiniaturaPorChallenge([], []).ContainsKey("c"));
    }

    [Fact]
    public void CodigoAnilist_Url_ReturnsImageMarkup()
    {
        Assert.Equal("img125(https://i.imgur.com/a.png)",
            BadgesUsuario.CodigoAnilist("https://i.imgur.com/a.png"));
    }

    [Theory]
    [InlineData(50, "img50(x)")]
    [InlineData(200, "img200(x)")]
    public void CodigoAnilist_CustomWidth_UsesWidthInMarkup(int ancho, string esperado)
    {
        Assert.Equal(esperado, BadgesUsuario.CodigoAnilist("x", ancho));
    }

    [Fact]
    public void Anchos_Always_IncludesDefaultWidth()
    {
        Assert.Contains(BadgesUsuario.AnchoPredeterminado, BadgesUsuario.Anchos);
    }

    [Fact]
    public void PaginasCodigo_CustomWidth_AppliesToEveryBadge()
    {
        List<GrupoBadges> grupos = [new("A", [B("a", 10, 1, url: "x"), B("b", 10, 2, url: "y")])];

        Assert.Equal(
            ["~~~\n# <a>__A__</a>\n~!img50(x) img50(y)!~\n~~~"],
            BadgesUsuario.PaginasCodigo(grupos, 4000, ancho: 50));
    }

    [Fact]
    public void PaginasCodigo_FitsInOnePage_CenteredWithBigTitlesAndSpoileredBadges()
    {
        List<GrupoBadges> grupos =
        [
            new("Staff Picks", [B("a", 20, 1, url: "x"), B("b", 20, 2, url: "y")]),
            new("Temáticos", [B("c", 10, 3, url: "z")])
        ];

        Assert.Equal(
            ["~~~\n# <a>__Staff Picks__</a>\n~!img125(x) img125(y)!~\n\n# <a>__Temáticos__</a>\n~!img125(z)!~\n~~~"],
            BadgesUsuario.PaginasCodigo(grupos, 4000));
    }

    [Fact]
    public void PaginasCodigo_CategoryDoesNotFitRemainingSpace_StartsNextPageWithinSameCentering()
    {
        List<GrupoBadges> grupos = [new("A", [B("a", 10, 1, url: "x")]), new("B", [B("b", 10, 2, url: "y")])];
        string pagina = "~~~\n# <a>__A__</a>\n~!img125(x)!~\n~~~";

        List<string> paginas = BadgesUsuario.PaginasCodigo(grupos, pagina.Length + 5);

        Assert.Equal(["~~~\n# <a>__A__</a>\n~!img125(x)!~", "# <a>__B__</a>\n~!img125(y)!~\n~~~"], paginas);
    }

    [Fact]
    public void PaginasCodigo_CategoryLongerThanPage_SplitsBetweenBadgesKeepingSingleSpoiler()
    {
        List<UsuarioBadge> badges = [B("a", 10, 1, url: "x"), B("b", 10, 2, url: "y"), B("c", 10, 3, url: "z")];
        string primera = "~~~\n# <a>__A__</a>\n~!img125(x) img125(y)!~\n~~~";

        List<string> paginas = BadgesUsuario.PaginasCodigo([new("A", badges)], primera.Length);

        Assert.Equal(["~~~\n# <a>__A__</a>\n~!img125(x) img125(y)", "img125(z)!~\n~~~"], paginas);
    }

    [Fact]
    public void PaginasCodigo_ManyPages_JoinedHaveOneCenteringAndOneSpoilerPerCategoryWithinLimit()
    {
        const int Limite = 60;
        List<GrupoBadges> grupos =
        [
            new("A", [.. Enumerable.Range(1, 20).Select(i => B("a", 10, i, url: $"a{i}"))]),
            new("B", [.. Enumerable.Range(1, 20).Select(i => B("b", 10, i, url: $"b{i}"))])
        ];

        List<string> paginas = BadgesUsuario.PaginasCodigo(grupos, Limite);
        string texto = string.Join('\n', paginas);

        Assert.True(paginas.Count > 2);
        Assert.All(paginas, p => Assert.True(p.Length <= Limite));
        Assert.StartsWith("~~~\n", texto);
        Assert.EndsWith("\n~~~", texto);
        Assert.Equal(3, texto.Split("~~~").Length);
        Assert.Equal(3, texto.Split("~!").Length);
        Assert.Equal(3, texto.Split("!~").Length);
        Assert.Equal(41, texto.Split("img125(").Length);
    }

    [Fact]
    public void PaginasCodigo_NoGroups_ReturnsEmpty()
    {
        Assert.Empty(BadgesUsuario.PaginasCodigo([], 4000));
    }
}
