using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Xp;

public class XpRankingTests
{
    private static UserXp User(long id, long total = 0, long booster = 0, long intercambios = 0,
        long eventos = 0, long challenges = 0, long otros = 0) =>
        new()
        {
            UserId = id,
            Total = total,
            Booster = booster,
            Intercambios = intercambios,
            Eventos = eventos,
            Challenges = challenges,
            Otros = otros
        };

    [Fact]
    public void Build_Total_SortsDescendingIncludesAll()
    {
        List<UserXp> users = [User(1, total: 100), User(2, total: 300), User(3, total: 0)];

        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build(users, XpRankingCategory.Total);

        Assert.Equal(3, ranking.Count);
        Assert.Equal((1, 300L, 2ul), (ranking[0].Rank, ranking[0].Score, ranking[0].UserId));
        Assert.Equal((2, 100L, 1ul), (ranking[1].Rank, ranking[1].Score, ranking[1].UserId));
        Assert.Equal((3, 0L, 3ul), (ranking[2].Rank, ranking[2].Score, ranking[2].UserId));
    }

    [Fact]
    public void Build_NonTotalCategory_ExcludesZeroScores()
    {
        List<UserXp> users = [User(1, intercambios: 50), User(2, intercambios: 0), User(3, intercambios: 200)];

        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build(users, XpRankingCategory.Intercambios);

        Assert.Equal(2, ranking.Count);
        Assert.Equal(3ul, ranking[0].UserId);
        Assert.Equal(1ul, ranking[1].UserId);
        Assert.DoesNotContain(ranking, e => e.UserId == 2);
    }

    [Fact]
    public void Build_Messages_IsTotalMinusOtherCategories()
    {
        // Total 1000, con 100 de cada categoría -> mensajes = 1000 - 500 = 500.
        UserXp u = User(1, total: 1000, booster: 100, intercambios: 100, eventos: 100, challenges: 100, otros: 100);

        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build([u], XpRankingCategory.Mensajes);

        Assert.Single(ranking);
        Assert.Equal(500, ranking[0].Score);
    }

    [Theory]
    [InlineData(XpRankingCategory.Intercambios, 30)]
    [InlineData(XpRankingCategory.Eventos, 40)]
    [InlineData(XpRankingCategory.Challenges, 50)]
    [InlineData(XpRankingCategory.Booster, 20)]
    [InlineData(XpRankingCategory.Otros, 60)]
    public void Build_SingleCategory_UsesThatCategoryScore(XpRankingCategory category, long esperado)
    {
        List<UserXp> users = [User(1, total: 1000, booster: 20, intercambios: 30, eventos: 40, challenges: 50, otros: 60)];

        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build(users, category);

        Assert.Equal(esperado, Assert.Single(ranking).Score);
    }

    [Fact]
    public void Build_NonTotalCategory_ExcludesNegativeScores()
    {
        List<UserXp> users = [User(1, total: 100, eventos: -10), User(2, total: 100, eventos: 5)];

        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build(users, XpRankingCategory.Eventos);

        Assert.Equal(2ul, Assert.Single(ranking).UserId);
    }

    [Fact]
    public void Build_EmptyList_ReturnsEmptyRanking()
    {
        Assert.Empty(XpRanking.Build([], XpRankingCategory.Total));
    }

    [Fact]
    public void ResolvePosition_AbsentUser_HasNoPosition()
    {
        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build([User(1, total: 100)], XpRankingCategory.Total);

        RankPosition pos = XpRanking.ResolvePosition(ranking, userId: 999);

        Assert.Equal(RankPositionKind.Absent, pos.Kind);
    }

    [Fact]
    public void ResolvePosition_SoleLeader_IsFirst()
    {
        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build([User(1, total: 100)], XpRankingCategory.Total);

        RankPosition pos = XpRanking.ResolvePosition(ranking, userId: 1);

        Assert.Equal(RankPositionKind.SoloLeader, pos.Kind);
        Assert.Equal(1, pos.PositionNumber);
    }

    [Fact]
    public void ResolvePosition_LeaderWithRivalBelow_ReturnsLeader()
    {
        List<UserXp> users = [User(1, total: 300), User(2, total: 100)];
        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build(users, XpRankingCategory.Total);

        RankPosition pos = XpRanking.ResolvePosition(ranking, userId: 1);

        Assert.Equal(RankPositionKind.Leader, pos.Kind);
        Assert.Equal(1, pos.PositionNumber);
        Assert.Equal(200, pos.Diff);
        Assert.Equal(2ul, pos.RivalUserId);
    }

    [Fact]
    public void ResolvePosition_BehindRival_ReturnsBehind()
    {
        List<UserXp> users = [User(1, total: 300), User(2, total: 100)];
        IReadOnlyList<XpRankEntry> ranking = XpRanking.Build(users, XpRankingCategory.Total);

        RankPosition pos = XpRanking.ResolvePosition(ranking, userId: 2);

        Assert.Equal(RankPositionKind.Behind, pos.Kind);
        Assert.Equal(2, pos.PositionNumber);
        Assert.Equal(200, pos.Diff);
        Assert.Equal(1ul, pos.RivalUserId);
    }

    private static readonly DateTime Hoy = new(2026, 1, 11);

    private static XpDiarioExtremos Extremos(long userId, DateTime primera, long ultimoXp) =>
        new() { UserId = userId, PrimeraFecha = primera, PrimerXp = 0, UltimaFecha = Hoy, UltimoXp = ultimoXp };

    [Fact]
    public void PuestoCotorreo_HigherDailyAverage_RanksAboveHigherTotal()
    {
        List<XpDiarioExtremos> extremos =
        [
            Extremos(1, new DateTime(2025, 1, 11), 3650),
            Extremos(2, new DateTime(2026, 1, 1), 1000)
        ];

        Assert.Equal(2, XpRanking.PuestoCotorreo(extremos, 1, Hoy));
        Assert.Equal(1, XpRanking.PuestoCotorreo(extremos, 2, Hoy));
    }

    [Fact]
    public void PuestoCotorreo_SameAverage_SharesPosition()
    {
        DateTime primera = new(2026, 1, 1);
        List<XpDiarioExtremos> extremos = [Extremos(1, primera, 500), Extremos(2, primera, 500), Extremos(3, primera, 100)];

        Assert.Equal(1, XpRanking.PuestoCotorreo(extremos, 2, Hoy));
        Assert.Equal(3, XpRanking.PuestoCotorreo(extremos, 3, Hoy));
    }

    [Fact]
    public void PuestoCotorreo_UserWithoutHistory_ReturnsNull()
    {
        Assert.Null(XpRanking.PuestoCotorreo([Extremos(1, new DateTime(2026, 1, 1), 500)], 9, Hoy));
    }
}
