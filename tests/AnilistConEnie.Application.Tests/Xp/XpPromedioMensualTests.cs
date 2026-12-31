using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Xp;

public class XpPromedioMensualTests
{
    private const int DiasMinimos = 7;

    private static UserDailyXp Reg(int year, int month, int day, long xp) =>
        new() { UserId = 1, Date = new DateTime(year, month, day), Xp = xp };

    [Fact]
    public void Calcular_EmptyHistory_ReturnsEmpty()
    {
        Assert.Empty(XpPromedioMensual.Calcular([], DiasMinimos));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(DiasMinimos)]
    public void Calcular_SingleRecord_ReturnsEmpty(int diasMinimos)
    {
        Assert.Empty(XpPromedioMensual.Calcular([Reg(2026, 1, 10, 100)], diasMinimos));
    }

    [Fact]
    public void Calcular_FullMonths_DividesGainByDaysOfEachMonth()
    {
        List<PromedioMes> resultado = XpPromedioMensual.Calcular(
            [Reg(2026, 1, 1, 1000), Reg(2026, 2, 1, 1310), Reg(2026, 3, 1, 1870)], DiasMinimos);

        Assert.Equal([new(new DateTime(2026, 1, 1), 10), new(new DateTime(2026, 2, 1), 20)], resultado);
    }

    [Fact]
    public void Calcular_UnorderedHistory_SortsByDate()
    {
        List<PromedioMes> resultado = XpPromedioMensual.Calcular([Reg(2026, 2, 1, 310), Reg(2026, 1, 1, 0)], DiasMinimos);

        Assert.Equal([new(new DateTime(2026, 1, 1), 10)], resultado);
    }

    [Fact]
    public void Calcular_PartialFirstAndLastMonths_DividesByElapsedDays()
    {
        List<PromedioMes> resultado = XpPromedioMensual.Calcular(
            [Reg(2026, 1, 22, 500), Reg(2026, 2, 1, 600), Reg(2026, 2, 11, 900)], DiasMinimos);

        Assert.Equal([new(new DateTime(2026, 1, 1), 10), new(new DateTime(2026, 2, 1), 30)], resultado);
    }

    [Fact]
    public void Calcular_EdgeMonthsBelowMinimumDays_OmitsThem()
    {
        List<PromedioMes> resultado = XpPromedioMensual.Calcular(
            [Reg(2026, 1, 30, 0), Reg(2026, 2, 1, 900), Reg(2026, 3, 1, 1180), Reg(2026, 3, 3, 5000)], DiasMinimos);

        Assert.Equal([new(new DateTime(2026, 2, 1), 10)], resultado);
    }

    [Fact]
    public void Calcular_GapOfSeveralMonths_SpreadsGainEvenly()
    {
        List<PromedioMes> resultado = XpPromedioMensual.Calcular([Reg(2026, 1, 1, 0), Reg(2026, 4, 1, 900)], DiasMinimos);

        Assert.Equal([1, 2, 3], resultado.Select(x => x.Mes.Month));
        Assert.All(resultado, x => Assert.Equal(10, x.XpPorDia, 6));
    }

    [Fact]
    public void Calcular_MonthWithLostXp_ReturnsZero()
    {
        List<PromedioMes> resultado = XpPromedioMensual.Calcular(
            [Reg(2026, 1, 1, 1000), Reg(2026, 2, 1, 200), Reg(2026, 3, 1, 480)], DiasMinimos);

        Assert.Equal([0d, 10d], resultado.Select(x => x.XpPorDia));
    }

    [Fact]
    public void Calcular_RepeatedDate_UsesLastRecord()
    {
        List<PromedioMes> resultado = XpPromedioMensual.Calcular(
            [Reg(2026, 1, 1, 0), Reg(2026, 2, 1, 100), Reg(2026, 2, 1, 310)], DiasMinimos);

        Assert.Equal([new(new DateTime(2026, 1, 1), 10)], resultado);
    }
}
