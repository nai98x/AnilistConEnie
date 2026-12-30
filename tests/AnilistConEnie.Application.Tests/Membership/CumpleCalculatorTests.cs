using AnilistConEnie.Application.Membership;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Membership;

public class CumpleCalculatorTests
{
    private static Usuario Cumple(long userId, int dia, int mes) =>
        new() { UserId = userId, CumpleDia = (short)dia, CumpleMes = (short)mes };

    [Theory]
    [InlineData(1, 1)]
    [InlineData(31, 12)]
    [InlineData(29, 2)]
    [InlineData(30, 6)]
    public void EsFechaValida_RealDates_ReturnsTrue(int dia, int mes)
    {
        Assert.True(CumpleCalculator.EsFechaValida(dia, mes));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(32, 1)]
    [InlineData(31, 2)]
    [InlineData(30, 2)]
    [InlineData(31, 4)]
    [InlineData(15, 0)]
    [InlineData(15, 13)]
    [InlineData(99, 99)]
    public void EsFechaValida_InvalidDates_ReturnsFalse(int dia, int mes)
    {
        Assert.False(CumpleCalculator.EsFechaValida(dia, mes));
    }

    [Theory]
    [InlineData(5, 7, true)]
    [InlineData(6, 7, false)]
    [InlineData(5, 8, false)]
    public void EsDelDia_DayAndMonth_ComparesBoth(int dia, int mes, bool esperado)
    {
        Assert.Equal(esperado, CumpleCalculator.EsDelDia(Cumple(1, dia, mes), new DateTime(2026, 7, 5)));
    }

    [Theory]
    [InlineData(2027, 2, 27, false)]
    [InlineData(2027, 2, 28, true)]
    [InlineData(2027, 3, 1, false)]
    [InlineData(2028, 2, 28, false)]
    [InlineData(2028, 2, 29, true)]
    public void EsDelDia_Feb29Birthday_FallsOnFeb28OnlyInNonLeapYears(int anio, int mes, int dia, bool esperado)
    {
        Assert.Equal(esperado, CumpleCalculator.EsDelDia(Cumple(1, 29, 2), new DateTime(anio, mes, dia)));
    }

    [Fact]
    public void EsDelDia_InvalidStoredDate_ReturnsFalse()
    {
        Assert.False(CumpleCalculator.EsDelDia(Cumple(1, 31, 2), new DateTime(2027, 2, 28)));
    }

    [Fact]
    public void EsDelDia_NoBirthday_ReturnsFalse()
    {
        Assert.False(CumpleCalculator.EsDelDia(new Usuario { UserId = 1 }, new DateTime(2027, 2, 28)));
    }

    [Fact]
    public void Proximos_Feb29InNonLeapYear_DoesNotThrow()
    {
        List<Usuario> cumples = [Cumple(1, 29, 2)];

        List<UserCumple> lista = CumpleCalculator.Proximos(cumples, new DateTime(2026, 1, 15), soloMes: false);

        Assert.Single(lista);
        Assert.Equal(28, lista[0].Proximo.Day);
        Assert.Equal(2, lista[0].Proximo.Month);
    }

    [Fact]
    public void Proximos_InvalidStoredDate_IsSkipped()
    {
        List<Usuario> cumples = [Cumple(1, 31, 2), Cumple(2, 10, 3)];

        List<UserCumple> lista = CumpleCalculator.Proximos(cumples, new DateTime(2026, 1, 15), soloMes: false);

        Assert.Single(lista);
        Assert.Equal(2, lista[0].Id);
    }

    [Fact]
    public void Proximos_PastAndUpcoming_UsesYearOfNextCelebration()
    {
        List<Usuario> cumples = [Cumple(1, 10, 3), Cumple(2, 10, 1)];

        List<UserCumple> lista = CumpleCalculator.Proximos(cumples, new DateTime(2026, 2, 15), soloMes: false);

        UserCumple marzo = lista.Single(x => x.Id == 1);
        Assert.Equal(new DateTime(2026, 3, 10), marzo.Proximo);
        Assert.Equal(DayOfWeek.Tuesday, marzo.Proximo.DayOfWeek);

        UserCumple enero = lista.Single(x => x.Id == 2);
        Assert.Equal(new DateTime(2027, 1, 10), enero.Proximo);
    }

    [Fact]
    public void Proximos_SoloMes_ExcludesOutsideNextMonth()
    {
        List<Usuario> cumples = [Cumple(1, 20, 1), Cumple(2, 20, 6)];

        List<UserCumple> lista = CumpleCalculator.Proximos(cumples, new DateTime(2026, 1, 15), soloMes: true);

        Assert.Single(lista);
        Assert.Equal(1, lista[0].Id);
    }

    [Fact]
    public void Proximos_SoloMesInDecember_IncludesNextJanuary()
    {
        List<Usuario> cumples = [Cumple(1, 5, 1), Cumple(2, 25, 1)];

        List<UserCumple> lista = CumpleCalculator.Proximos(cumples, new DateTime(2026, 12, 20, 15, 0, 0), soloMes: true);

        Assert.Single(lista);
        Assert.Equal(1, lista[0].Id);
        Assert.Equal(new DateTime(2027, 1, 5), lista[0].Proximo);
    }

    [Fact]
    public void Proximos_BirthdayToday_NextCelebrationIsNextYearAndExcludedFromMonth()
    {
        // Los que cumplen hoy se muestran aparte ("Cumplen años hoy"): su próximo festejo es el año que viene.
        List<Usuario> cumples = [Cumple(1, 17, 10)];
        DateTime ahora = new(2026, 10, 17, 15, 0, 0);

        Assert.Equal(new DateTime(2027, 10, 17), CumpleCalculator.Proximos(cumples, ahora, soloMes: false).Single().Proximo);
        Assert.Empty(CumpleCalculator.Proximos(cumples, ahora, soloMes: true));
    }

    [Theory]
    [InlineData(17, "es hoy")]
    [InlineData(18, "es mañana")]
    [InlineData(19, "faltan 2 días")]
    [InlineData(31, "faltan 14 días")]
    public void TextoFaltante_CalendarDays_IgnoresTimeOfDay(int dia, string esperado)
    {
        Assert.Equal(esperado, CumpleCalculator.TextoFaltante(new DateTime(2026, 10, dia), new DateTime(2026, 10, 17, 23, 30, 0)));
    }
}
