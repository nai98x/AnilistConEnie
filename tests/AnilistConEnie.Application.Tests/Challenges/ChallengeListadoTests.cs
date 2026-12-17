using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Challenges;

public class ChallengeListadoTests
{
    private static readonly List<ChallengeCategoria> Categorias =
    [
        new() { Id = 10, Nombre = "Temáticos", Orden = 2 },
        new() { Id = 20, Nombre = "Staff Picks", Orden = 1 }
    ];

    private static Challenge C(string nombre, long categoria, int actividad, DateTime? vencimiento = null) => new()
    {
        Nombre = nombre,
        CategoriaId = categoria,
        Link = $"https://anilist.co/activity/{actividad}",
        Vencimiento = vencimiento
    };

    [Fact]
    public void PorCategoria_MixedChallenges_GroupsInCategoryOrder()
    {
        List<GrupoCategoria> grupos = ChallengeListado.PorCategoria([C("a", 10, 1), C("b", 20, 2)], Categorias);

        Assert.Equal(["Staff Picks", "Temáticos"], grupos.Select(g => g.Categoria));
    }

    [Fact]
    public void PorCategoria_SameCategory_OrdersByPostDate()
    {
        List<GrupoCategoria> grupos = ChallengeListado.PorCategoria(
            [C("Añiversario V", 20, 900), C("Añiversario", 20, 100), C("Añiversario II", 20, 500)], Categorias);

        Assert.Equal(["Añiversario", "Añiversario II", "Añiversario V"], grupos.Single().Challenges.Select(c => c.Nombre));
    }

    [Fact]
    public void PorCategoria_LinkWithoutActivityId_GoesLastByName()
    {
        Challenge sinId = new() { Nombre = "aaa", CategoriaId = 10, Link = "https://anilist.co/forum" };

        List<GrupoCategoria> grupos = ChallengeListado.PorCategoria([sinId, C("zzz", 10, 5)], Categorias);

        Assert.Equal(["zzz", "aaa"], grupos.Single().Challenges.Select(c => c.Nombre));
    }

    [Fact]
    public void PorCategoria_ByDueDate_OrdersByDueDateFirst()
    {
        DateTime hoy = new(2026, 1, 1);
        List<GrupoCategoria> grupos = ChallengeListado.PorCategoria(
            [C("lejos", 10, 1, hoy.AddDays(30)), C("pronto", 10, 2, hoy.AddDays(1))], Categorias, porVencimiento: true);

        Assert.Equal(["pronto", "lejos"], grupos.Single().Challenges.Select(c => c.Nombre));
    }

    [Fact]
    public void PorCategoria_UnknownCategory_GoesLastAsUncategorized()
    {
        List<GrupoCategoria> grupos = ChallengeListado.PorCategoria([C("x", 99, 1), C("y", 10, 2)], Categorias);

        Assert.Equal(["Temáticos", ChallengeListado.SinCategoria], grupos.Select(g => g.Categoria));
    }

    [Fact]
    public void EnOrden_WrappedItems_SameOrderAsPorCategoriaWithCategoryName()
    {
        List<(int Xp, Challenge Challenge)> items = [(1, C("tema", 10, 1)), (2, C("2023", 20, 90)), (3, C("2022", 20, 50))];

        List<(string Categoria, (int Xp, Challenge Challenge) Item)> orden = ChallengeListado.EnOrden(items, x => x.Challenge, Categorias);

        Assert.Equal([("Staff Picks", 3), ("Staff Picks", 2), ("Temáticos", 1)], orden.Select(x => (x.Categoria, x.Item.Xp)));
    }

    [Fact]
    public void PorCategoria_NoChallenges_ReturnsEmpty()
    {
        Assert.Empty(ChallengeListado.PorCategoria([], Categorias));
    }
}
