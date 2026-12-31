using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Xp;

public class XpRankingAnualTests
{
    private static readonly Dictionary<long, long> Vacio = [];

    private static XpDiarioExtremos Extremos(long id, DateTime primera) => new() { UserId = id, PrimeraFecha = primera };

    [Fact]
    public void AniosDisponibles_HistoryStartsMidYear_ExcludesThatYear()
    {
        IReadOnlyList<int> anios = XpRankingAnual.AniosDisponibles(
            [Extremos(1, new DateTime(2025, 3, 1)), Extremos(2, new DateTime(2024, 6, 10))], new DateOnly(2026, 12, 31));

        Assert.Equal([2026, 2025], anios);
    }

    [Fact]
    public void AniosDisponibles_HistoryStartsOnJanuaryFirst_IncludesThatYear()
    {
        IReadOnlyList<int> anios = XpRankingAnual.AniosDisponibles(
            [Extremos(1, new DateTime(2024, 1, 1))], new DateOnly(2026, 5, 10));

        Assert.Equal([2026, 2025, 2024], anios);
    }

    [Fact]
    public void AniosDisponibles_HistoryStartsInCurrentYear_ReturnsCurrentYear()
    {
        IReadOnlyList<int> anios = XpRankingAnual.AniosDisponibles(
            [Extremos(1, new DateTime(2026, 6, 10))], new DateOnly(2026, 7, 15));

        Assert.Equal([2026], anios);
    }

    [Fact]
    public void AniosDisponibles_NoHistory_ReturnsCurrentYear()
    {
        Assert.Equal([2026], XpRankingAnual.AniosDisponibles([], new DateOnly(2026, 7, 15)));
    }

    [Fact]
    public void Fin_PastYear_ReturnsDecemberLast()
    {
        Assert.Equal(new DateOnly(2025, 12, 31), XpRankingAnual.Fin(2025, new DateOnly(2026, 7, 15)));
    }

    [Fact]
    public void Fin_CurrentYear_ReturnsToday()
    {
        DateOnly hoy = new(2026, 7, 15);

        Assert.Equal(hoy, XpRankingAnual.Fin(2026, hoy));
    }

    [Fact]
    public void Build_SeveralUsers_SortsByDeltaDescendingWithRanks()
    {
        Dictionary<long, long> cierres = new() { [1] = 500, [2] = 1000, [3] = 300 };
        Dictionary<long, long> baselines = new() { [1] = 100, [2] = 900, [3] = 0 };

        IReadOnlyList<XpRankEntry> ranking = XpRankingAnual.Build(cierres, baselines, Vacio);

        Assert.Equal([new XpRankEntry(1, 400, 1), new XpRankEntry(2, 300, 3), new XpRankEntry(3, 100, 2)], ranking);
    }

    [Fact]
    public void Build_UserWithoutBaseline_CountsFromFirstRecord()
    {
        IReadOnlyList<XpRankEntry> ranking = XpRankingAnual.Build(
            new Dictionary<long, long> { [1] = 62_501 }, Vacio, new Dictionary<long, long> { [1] = 61_724 });

        Assert.Equal([new XpRankEntry(1, 777, 1)], ranking);
    }

    [Fact]
    public void Build_UserWithBaseline_IgnoresFirstRecord()
    {
        IReadOnlyList<XpRankEntry> ranking = XpRankingAnual.Build(
            new Dictionary<long, long> { [1] = 500 }, new Dictionary<long, long> { [1] = 200 }, new Dictionary<long, long> { [1] = 50 });

        Assert.Equal([new XpRankEntry(1, 300, 1)], ranking);
    }

    [Fact]
    public void Build_UserWithoutAnyRecord_CountsWholeTotal()
    {
        Assert.Equal([new XpRankEntry(1, 80, 1)], XpRankingAnual.Build(new Dictionary<long, long> { [1] = 80 }, Vacio, Vacio));
    }

    [Fact]
    public void Build_NothingGainedOrNegative_IsExcluded()
    {
        Dictionary<long, long> cierres = new() { [1] = 100, [2] = 100 };
        Dictionary<long, long> baselines = new() { [1] = 100, [2] = 150 };

        Assert.Empty(XpRankingAnual.Build(cierres, baselines, Vacio));
    }
}
