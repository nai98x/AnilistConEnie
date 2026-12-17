using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Xp;

public class XpHistorialMuestreoTests
{
    private static readonly DateTime Hoy = new(2026, 12, 17);

    private static UserDailyXp Reg(int year, int month, int day, long xp) =>
        new() { UserId = 1, Date = new DateTime(year, month, day), Xp = xp };

    private static List<DateTime> Fechas(List<UserDailyXp> resultado) => [.. resultado.Select(x => x.Date)];

    [Fact]
    public void Muestrear_EmptyHistory_ReturnsEmpty()
    {
        Assert.Empty(XpHistorialMuestreo.Muestrear([], Hoy, 60));
    }

    [Fact]
    public void Muestrear_PreviousYears_KeepsFirstRecordPerQuarter()
    {
        List<UserDailyXp> historial =
        [
            Reg(2025, 2, 10, 20), Reg(2025, 1, 5, 10), Reg(2025, 3, 30, 30),
            Reg(2025, 4, 1, 40), Reg(2025, 6, 30, 50),
            Reg(2024, 12, 31, 5)
        ];

        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(historial, Hoy, 60);

        Assert.Equal([new(2024, 12, 31), new(2025, 1, 5), new(2025, 4, 1)], Fechas(resultado));
    }

    [Fact]
    public void Muestrear_CurrentYearBeforeCurrentMonth_KeepsFirstRecordPerMonth()
    {
        List<UserDailyXp> historial =
        [
            Reg(2026, 1, 20, 20), Reg(2026, 1, 3, 10),
            Reg(2026, 11, 30, 40), Reg(2026, 11, 1, 30)
        ];

        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(historial, Hoy, 60);

        Assert.Equal([new(2026, 1, 3), new(2026, 11, 1)], Fechas(resultado));
    }

    [Fact]
    public void Muestrear_CurrentMonthPastWeeks_KeepsFirstRecordPerWeek()
    {
        List<UserDailyXp> historial =
        [
            Reg(2026, 12, 2, 20), Reg(2026, 12, 1, 10),
            Reg(2026, 12, 9, 40), Reg(2026, 12, 7, 30)
        ];

        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(historial, Hoy, 60);

        Assert.Equal([new(2026, 12, 1), new(2026, 12, 7)], Fechas(resultado));
    }

    [Fact]
    public void Muestrear_CurrentWeekWithTodayRecord_UsesTodayRecord()
    {
        List<UserDailyXp> historial =
        [
            Reg(2026, 12, 14, 10), Reg(2026, 12, 15, 20),
            new() { UserId = 1, Date = Hoy.AddHours(15), Xp = 30 }
        ];

        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(historial, Hoy, 60);

        UserDailyXp unico = Assert.Single(resultado);
        Assert.Equal(30, unico.Xp);
    }

    [Fact]
    public void Muestrear_CurrentWeekWithoutTodayRecord_UsesFirstRecordOfWeek()
    {
        List<UserDailyXp> historial = [Reg(2026, 12, 16, 20), Reg(2026, 12, 14, 10)];

        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(historial, Hoy, 60);

        UserDailyXp unico = Assert.Single(resultado);
        Assert.Equal(10, unico.Xp);
    }

    [Fact]
    public void Muestrear_MixedPeriods_ReturnsOrderedByDate()
    {
        List<UserDailyXp> historial = [Reg(2026, 12, 14, 30), Reg(2025, 5, 1, 10), Reg(2026, 3, 1, 20)];

        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(historial, Hoy, 60);

        Assert.Equal([new(2025, 5, 1), new(2026, 3, 1), new(2026, 12, 14)], Fechas(resultado));
    }

    [Fact]
    public void Muestrear_MoreThanMaximum_KeepsMostRecent()
    {
        List<UserDailyXp> historial = [.. Enumerable.Range(0, 8).Select(i => Reg(2020 + i / 4, i % 4 * 3 + 1, 1, i))];

        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(historial, Hoy, 3);

        Assert.Equal([5L, 6L, 7L], resultado.Select(x => x.Xp));
    }

    [Fact]
    public void Muestrear_JanuaryFirstWeekCrossingYear_ExcludesPreviousDecemberFromWeeks()
    {
        DateTime hoy = new(2027, 1, 2);
        List<UserDailyXp> historial = [Reg(2026, 12, 28, 10), Reg(2027, 1, 1, 20)];

        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(historial, hoy, 60);

        Assert.Equal([new(2026, 12, 28), new(2027, 1, 1)], Fechas(resultado));
    }
}
