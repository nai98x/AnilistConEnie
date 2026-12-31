using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Xp;

public class XpRankingAnualTests
{
    private const int Tolerancia = 7;

    private static readonly DateOnly Creacion = new(2021, 7, 7);

    private static readonly DateOnly Enero2023 = new(2023, 1, 1);

    private static XpDiarioExtremos Extremos(long id, DateTime primera) => new() { UserId = id, PrimeraFecha = primera };

    private static XpDiarioVecinos Vecinos(long id, (DateTime Fecha, long Xp)? previa = null, (DateTime Fecha, long Xp)? siguiente = null) => new()
    {
        UserId = id,
        FechaPrevia = previa?.Fecha,
        XpPrevia = previa?.Xp,
        FechaSiguiente = siguiente?.Fecha,
        XpSiguiente = siguiente?.Xp
    };

    [Fact]
    public void AniosDisponibles_HistoryStartsMidYear_ExcludesThatYear()
    {
        IReadOnlyList<int> anios = XpRankingAnual.AniosDisponibles(
            [Extremos(1, new DateTime(2025, 3, 1)), Extremos(2, new DateTime(2024, 6, 10))], Creacion, new DateOnly(2026, 12, 31));

        Assert.Equal([2026, 2025], anios);
    }

    [Fact]
    public void AniosDisponibles_HistoryStartsOnJanuaryFirst_IncludesThatYear()
    {
        IReadOnlyList<int> anios = XpRankingAnual.AniosDisponibles(
            [Extremos(1, new DateTime(2024, 1, 1))], Creacion, new DateOnly(2026, 5, 10));

        Assert.Equal([2026, 2025, 2024], anios);
    }

    [Fact]
    public void AniosDisponibles_HistoryStartsInCurrentYear_ReturnsCurrentYear()
    {
        IReadOnlyList<int> anios = XpRankingAnual.AniosDisponibles(
            [Extremos(1, new DateTime(2026, 6, 10))], Creacion, new DateOnly(2026, 7, 15));

        Assert.Equal([2026], anios);
    }

    [Fact]
    public void AniosDisponibles_HistoryStartsInServerCreationYear_IncludesThatYear()
    {
        IReadOnlyList<int> anios = XpRankingAnual.AniosDisponibles(
            [Extremos(1, new DateTime(2021, 7, 9))], Creacion, new DateOnly(2023, 5, 10));

        Assert.Equal([2023, 2022, 2021], anios);
    }

    [Fact]
    public void AniosDisponibles_NoHistory_ReturnsCurrentYear()
    {
        Assert.Equal([2026], XpRankingAnual.AniosDisponibles([], Creacion, new DateOnly(2026, 7, 15)));
    }

    [Fact]
    public void Inicio_ServerCreationYear_ReturnsCreationDate()
    {
        Assert.Equal(Creacion, XpRankingAnual.Inicio(2021, Creacion));
    }

    [Fact]
    public void Inicio_LaterYear_ReturnsJanuaryFirst()
    {
        Assert.Equal(new DateOnly(2022, 1, 1), XpRankingAnual.Inicio(2022, Creacion));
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

    [Theory]
    [InlineData(2022, true)]
    [InlineData(2024, true)]
    [InlineData(2025, false)]
    public void TieneDatosParciales_Year_DependsOnDailyHistoryStart(int anio, bool esperado)
    {
        Assert.Equal(esperado, XpRankingAnual.TieneDatosParciales(anio));
    }

    [Theory]
    [InlineData(2022, 12, 25, 100L)]
    [InlineData(2022, 12, 24, null)]
    public void AcumuladoA_OnlyPreviousCapture_RequiresTolerance(int anio, int mes, int dia, long? esperado)
    {
        Assert.Equal(esperado, XpRankingAnual.AcumuladoA(Enero2023, Vecinos(1, previa: (new DateTime(anio, mes, dia), 100)), Tolerancia));
    }

    [Theory]
    [InlineData(8, 100L)]
    [InlineData(9, null)]
    public void AcumuladoA_OnlyNextCapture_RequiresTolerance(int dia, long? esperado)
    {
        Assert.Equal(esperado, XpRankingAnual.AcumuladoA(Enero2023, Vecinos(1, siguiente: (new DateTime(2023, 1, dia), 100)), Tolerancia));
    }

    [Theory]
    [InlineData(28, 3, 200L)]
    [InlineData(30, 5, 100L)]
    [InlineData(30, 3, 100L)]
    public void AcumuladoA_BothCapturesInTolerance_ReturnsClosestPreferringPrevious(int diaPrevio, int diaSiguiente, long esperado)
    {
        XpDiarioVecinos vecinos = Vecinos(1, (new DateTime(2022, 12, diaPrevio), 100), (new DateTime(2023, 1, diaSiguiente), 200));

        Assert.Equal(esperado, XpRankingAnual.AcumuladoA(Enero2023, vecinos, Tolerancia));
    }

    [Fact]
    public void AcumuladoA_FarCapturesWithSameXp_ReturnsThatXp()
    {
        XpDiarioVecinos vecinos = Vecinos(1, (new DateTime(2022, 6, 1), 100), (new DateTime(2023, 9, 1), 100));

        Assert.Equal(100, XpRankingAnual.AcumuladoA(Enero2023, vecinos, Tolerancia));
    }

    [Fact]
    public void AcumuladoA_FarCapturesWithDifferentXp_ReturnsNull()
    {
        XpDiarioVecinos vecinos = Vecinos(1, (new DateTime(2022, 6, 1), 100), (new DateTime(2023, 9, 1), 300));

        Assert.Null(XpRankingAnual.AcumuladoA(Enero2023, vecinos, Tolerancia));
    }

    [Fact]
    public void AcumuladoA_OldRecordFromDailyHistory_ReturnsThatXp()
    {
        XpDiarioVecinos vecinos = Vecinos(1, (new DateTime(2024, 6, 10), 100), (new DateTime(2025, 9, 1), 300));

        Assert.Equal(100, XpRankingAnual.AcumuladoA(new DateOnly(2025, 1, 1), vecinos, Tolerancia));
    }

    [Fact]
    public void Acumulados_UnknownUser_IsExcluded()
    {
        Dictionary<long, long> acumulados = XpRankingAnual.Acumulados(
            Enero2023,
            [Vecinos(1, previa: (new DateTime(2022, 12, 31), 100)), Vecinos(2, previa: (new DateTime(2022, 5, 1), 50))],
            Tolerancia);

        Assert.Equal(new Dictionary<long, long> { [1] = 100 }, acumulados);
    }

    [Fact]
    public void Build_SeveralUsers_SortsByDeltaDescendingWithRanks()
    {
        Dictionary<long, long> cierres = new() { [1] = 500, [2] = 1000, [3] = 300 };
        DateTime enero = new(2023, 1, 1);

        IReadOnlyList<XpRankEntry> ranking = XpRankingAnual.Build(
            2023, Creacion, cierres, [Vecinos(1, (enero, 100)), Vecinos(2, (enero, 900)), Vecinos(3, (enero, 0))], Tolerancia);

        Assert.Equal([new XpRankEntry(1, 400, 1), new XpRankEntry(2, 300, 3), new XpRankEntry(3, 100, 2)], ranking);
    }

    [Fact]
    public void Build_UserWithoutPreviousRecord_CountsFromFirstRecord()
    {
        IReadOnlyList<XpRankEntry> ranking = XpRankingAnual.Build(
            2026, Creacion, new Dictionary<long, long> { [1] = 62_501 }, [Vecinos(1, siguiente: (new DateTime(2026, 6, 27), 61_724))], Tolerancia);

        Assert.Equal([new XpRankEntry(1, 777, 1)], ranking);
    }

    [Fact]
    public void Build_ServerCreationYear_CountsWholeTotal()
    {
        IReadOnlyList<XpRankEntry> ranking = XpRankingAnual.Build(
            2021, Creacion, new Dictionary<long, long> { [1] = 5000 }, [Vecinos(1, siguiente: (new DateTime(2021, 9, 1), 2000))], Tolerancia);

        Assert.Equal([new XpRankEntry(1, 5000, 1)], ranking);
    }

    [Fact]
    public void Build_UserWithOnlyFarPreviousCapture_IsExcluded()
    {
        XpDiarioVecinos vecinos = Vecinos(1, (new DateTime(2023, 10, 1), 100), (new DateTime(2026, 6, 27), 900));

        Assert.Empty(XpRankingAnual.Build(2026, Creacion, new Dictionary<long, long> { [1] = 900 }, [vecinos], Tolerancia));
    }

    [Fact]
    public void Build_UserWithoutAnyRecord_CountsWholeTotal()
    {
        Assert.Equal([new XpRankEntry(1, 80, 1)], XpRankingAnual.Build(2026, Creacion, new Dictionary<long, long> { [1] = 80 }, [], Tolerancia));
    }

    [Fact]
    public void Build_NothingGainedOrNegative_IsExcluded()
    {
        DateTime enero = new(2023, 1, 1);

        Assert.Empty(XpRankingAnual.Build(
            2023, Creacion, new Dictionary<long, long> { [1] = 100, [2] = 100 }, [Vecinos(1, (enero, 100)), Vecinos(2, (enero, 150))], Tolerancia));
    }
}
