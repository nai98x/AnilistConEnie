using AnilistConEnie.Application.Starboard;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Starboard;

public class StarboardRankingTests
{
    private static EstrellasUsuario Total(ulong autor, int estrellas, int mensajes) =>
        new() { AutorId = autor, Estrellas = estrellas, Mensajes = mensajes };

    [Fact]
    public void Build_TiedUsers_SharePositionAndNextOneSkips() =>
        Assert.Equal(
            [new PuestoStarboard(1, 4, 30, 2), new PuestoStarboard(2, 2, 20, 1), new PuestoStarboard(2, 1, 20, 3), new PuestoStarboard(4, 3, 5, 1)],
            StarboardRanking.Build([Total(1, 20, 3), Total(2, 20, 1), Total(3, 5, 1), Total(4, 30, 2)], new HashSet<ulong>()));

    [Fact]
    public void Build_ExcludedUser_DoesNotTakePosition() =>
        Assert.Equal(
            [new PuestoStarboard(1, 2, 10, 1)],
            StarboardRanking.Build([Total(1, 50, 5), Total(2, 10, 1)], new HashSet<ulong> { 1 }));

    [Fact]
    public void Build_NoTotals_ReturnsEmpty() =>
        Assert.Empty(StarboardRanking.Build([], new HashSet<ulong>()));
}
