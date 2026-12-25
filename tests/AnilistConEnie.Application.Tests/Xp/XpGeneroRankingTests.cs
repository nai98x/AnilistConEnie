using AnilistConEnie.Application.Xp;

namespace AnilistConEnie.Application.Tests.Xp;

public class XpGeneroRankingTests
{
    private const ulong GeneroA = 100;
    private const ulong GeneroB = 200;

    [Fact]
    public void Build_SeveralGenders_SumsXpAndSortsDescending()
    {
        List<XpRankEntry> ranking = [new(1, 500, 1), new(2, 400, 2), new(3, 300, 3)];
        Dictionary<ulong, ulong> generos = new() { [1] = GeneroA, [2] = GeneroB, [3] = GeneroB };

        IReadOnlyList<GeneroXp> result = XpGeneroRanking.Build(ranking, generos, cantidadTop: 3);

        Assert.Equal([(GeneroB, 700L), (GeneroA, 500L)], result.Select(x => (x.GeneroId, x.Xp)));
    }

    [Fact]
    public void Build_MoreUsersThanTop_LimitsTopButSumsEveryone()
    {
        List<XpRankEntry> ranking = [new(1, 400, 1), new(2, 300, 2), new(3, 200, 3), new(4, 100, 4)];
        Dictionary<ulong, ulong> generos = ranking.ToDictionary(x => x.UserId, _ => GeneroA);

        GeneroXp genero = Assert.Single(XpGeneroRanking.Build(ranking, generos, cantidadTop: 3));

        Assert.Equal([1ul, 2ul, 3ul], genero.Top.Select(x => x.UserId));
        Assert.Equal(1000, genero.Xp);
    }

    [Fact]
    public void Build_MixedRanking_RanksAreRelativeToGender()
    {
        List<XpRankEntry> ranking = [new(1, 500, 1), new(2, 400, 2), new(3, 300, 3)];
        Dictionary<ulong, ulong> generos = new() { [1] = GeneroA, [2] = GeneroB, [3] = GeneroB };

        GeneroXp genero = XpGeneroRanking.Build(ranking, generos, cantidadTop: 3).Single(x => x.GeneroId == GeneroB);

        Assert.Equal([new XpRankEntry(1, 400, 2), new XpRankEntry(2, 300, 3)], genero.Top);
    }

    [Fact]
    public void Build_UsersWithoutGenderOrXp_AreOmitted()
    {
        List<XpRankEntry> ranking = [new(1, 500, 1), new(2, 400, 2), new(3, 0, 3)];
        Dictionary<ulong, ulong> generos = new() { [2] = GeneroA, [3] = GeneroB };

        GeneroXp genero = Assert.Single(XpGeneroRanking.Build(ranking, generos, cantidadTop: 3));

        Assert.Equal((GeneroA, 400L), (genero.GeneroId, genero.Xp));
    }

    [Fact]
    public void Build_EmptyRanking_ReturnsEmpty()
    {
        Assert.Empty(XpGeneroRanking.Build([], new Dictionary<ulong, ulong>(), cantidadTop: 3));
    }
}
