using AnilistConEnie.Application.Membership;

namespace AnilistConEnie.Application.Tests.Membership;

public class FundadorCalculatorTests
{
    private static readonly DateTimeOffset Creacion = new(2023, 10, 28, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EsFundador_JoinedAtCreation_ReturnsTrue()
    {
        Assert.True(FundadorCalculator.EsFundador(Creacion, Creacion));
    }

    [Fact]
    public void EsFundador_JoinedNextCalendarDayWithin24Hours_ReturnsTrue()
    {
        DateTimeOffset entrada = new(2023, 10, 29, 21, 59, 0, TimeSpan.Zero);

        Assert.True(FundadorCalculator.EsFundador(entrada, Creacion));
    }

    [Fact]
    public void EsFundador_JoinedExactly24HoursLater_ReturnsFalse()
    {
        Assert.False(FundadorCalculator.EsFundador(Creacion.AddHours(24), Creacion));
    }

    [Fact]
    public void EsFundador_JoinedBeforeCreation_ReturnsFalse()
    {
        Assert.False(FundadorCalculator.EsFundador(Creacion.AddMinutes(-1), Creacion));
    }

    [Fact]
    public void EsFundador_DifferentOffsets_ComparesInstants()
    {
        DateTimeOffset entradaArgentina = new(2023, 10, 29, 18, 30, 0, TimeSpan.FromHours(-3));

        Assert.True(FundadorCalculator.EsFundador(entradaArgentina, Creacion));
    }
}
