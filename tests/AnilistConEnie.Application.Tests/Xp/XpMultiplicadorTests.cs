using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;

namespace AnilistConEnie.Application.Tests.Xp;

public class XpMultiplicadorTests
{
    private static readonly DateTime Ahora = new(2026, 12, 10, 15, 0, 0, DateTimeKind.Utc);

    private static MultiplicadorXp Multiplicador(decimal valor, DateTime desde, DateTime hasta, long id = 1, long? userId = null) =>
        new() { Id = id, Multiplicador = valor, Desde = desde, Hasta = hasta, UserId = userId };

    [Theory]
    [InlineData(RangoEnum.Miembro, false)]
    [InlineData(RangoEnum.Tama, true)]
    [InlineData(RangoEnum.Teiou, true)]
    public void Corresponde_EnoughSeniority_DependsOnRank(RangoEnum rango, bool esperado)
    {
        Assert.Equal(esperado, XpMultiplicador.Corresponde(rango, Ahora.AddYears(-1), Ahora, 1));
    }

    [Fact]
    public void Corresponde_ExactlyMinimumSeniority_ReturnsTrue()
    {
        Assert.True(XpMultiplicador.Corresponde(RangoEnum.Tama, Ahora.AddMonths(-1), Ahora, 1));
    }

    [Fact]
    public void Corresponde_JustUnderMinimumSeniority_ReturnsFalse()
    {
        Assert.False(XpMultiplicador.Corresponde(RangoEnum.Teiou, Ahora.AddMonths(-1).AddSeconds(1), Ahora, 1));
    }

    [Fact]
    public void Vigente_NoMultipliers_ReturnsNull()
    {
        Assert.Null(XpMultiplicador.Vigente([], Ahora));
    }

    [Fact]
    public void Vigente_OnlyFutureOrPast_ReturnsNull()
    {
        List<MultiplicadorXp> lista =
        [
            Multiplicador(2m, Ahora.AddHours(1), Ahora.AddHours(2)),
            Multiplicador(3m, Ahora.AddHours(-2), Ahora.AddHours(-1))
        ];

        Assert.Null(XpMultiplicador.Vigente(lista, Ahora));
    }

    [Fact]
    public void Vigente_StartInclusiveEndExclusive_RespectsBounds()
    {
        MultiplicadorXp empiezaAhora = Multiplicador(2m, Ahora, Ahora.AddHours(1));
        MultiplicadorXp terminaAhora = Multiplicador(3m, Ahora.AddHours(-1), Ahora);

        Assert.Same(empiezaAhora, XpMultiplicador.Vigente([empiezaAhora, terminaAhora], Ahora));
    }

    [Fact]
    public void Vigente_Overlapping_ReturnsHighest()
    {
        MultiplicadorXp mes = Multiplicador(1.5m, Ahora.AddDays(-5), Ahora.AddDays(5), 1);
        MultiplicadorXp finde = Multiplicador(3m, Ahora.AddHours(-1), Ahora.AddHours(1), 2);

        Assert.Same(finde, XpMultiplicador.Vigente([mes, finde], Ahora));
    }

    [Fact]
    public void Vigente_OnlyUserPromotion_ReturnsNull()
    {
        Assert.Null(XpMultiplicador.Vigente([Multiplicador(2m, Ahora, Ahora.AddHours(1), userId: 10)], Ahora));
    }

    [Fact]
    public void PromocionVigente_OwnPromotion_ReturnsPromotion()
    {
        MultiplicadorXp promocion = Multiplicador(2m, Ahora, Ahora.AddHours(1), userId: 10);

        Assert.Same(promocion, XpMultiplicador.PromocionVigente([promocion], 10, Ahora));
    }

    [Fact]
    public void PromocionVigente_AnotherUsersPromotion_ReturnsNull()
    {
        Assert.Null(XpMultiplicador.PromocionVigente([Multiplicador(2m, Ahora, Ahora.AddHours(1), userId: 10)], 11, Ahora));
    }

    [Fact]
    public void PromocionVigente_OnlyGeneral_ReturnsNull()
    {
        Assert.Null(XpMultiplicador.PromocionVigente([Multiplicador(2m, Ahora, Ahora.AddHours(1))], 10, Ahora));
    }

    [Fact]
    public void PromocionVigente_Overlapping_ReturnsHighest()
    {
        MultiplicadorXp menor = Multiplicador(1.5m, Ahora, Ahora.AddHours(1), 1, 10);
        MultiplicadorXp mayor = Multiplicador(2m, Ahora, Ahora.AddHours(1), 2, 10);

        Assert.Same(mayor, XpMultiplicador.PromocionVigente([menor, mayor], 10, Ahora));
    }

    [Fact]
    public void PromocionVigente_ExpiredPromotion_ReturnsNull()
    {
        Assert.Null(XpMultiplicador.PromocionVigente([Multiplicador(2m, Ahora.AddHours(-1), Ahora, userId: 10)], 10, Ahora));
    }

    [Theory]
    [InlineData(1, 1.01)]
    [InlineData(50, 1.5)]
    [InlineData(100, 2.0)]
    [InlineData(9900, 100.0)]
    public void DesdePorcentaje_Percentage_ReturnsMultiplier(int porcentaje, double esperado)
    {
        Assert.Equal((decimal)esperado, XpMultiplicador.DesdePorcentaje(porcentaje));
    }

    [Fact]
    public void Efectivo_NothingActive_ReturnsOne()
    {
        Assert.Equal(1m, XpMultiplicador.Efectivo(null, null, null));
    }

    [Fact]
    public void Efectivo_OnlyGeneral_ReturnsGeneral()
    {
        Assert.Equal(3m, XpMultiplicador.Efectivo(Multiplicador(3m, Ahora, Ahora.AddDays(1)), null, null));
    }

    [Fact]
    public void Efectivo_OnlyPromotion_ReturnsPromotion()
    {
        Assert.Equal(2m, XpMultiplicador.Efectivo(null, Multiplicador(2m, Ahora, Ahora.AddDays(1), userId: 10), null));
    }

    [Theory]
    [InlineData(3.0, 2.0, 6.0)]
    [InlineData(1.5, 1.5, 2.25)]
    public void Efectivo_GeneralAndPromotion_MultipliesBoth(double general, double promocion, double esperado)
    {
        Assert.Equal((decimal)esperado, XpMultiplicador.Efectivo(
            Multiplicador((decimal)general, Ahora, Ahora.AddDays(1)),
            Multiplicador((decimal)promocion, Ahora, Ahora.AddDays(1), 2, 10),
            null));
    }

    [Theory]
    [InlineData(6.0)]
    [InlineData(2.0)]
    public void Efectivo_GrinchWithGeneralAndPromotion_GrinchOverridesBoth(double grinch)
    {
        Assert.Equal((decimal)grinch, XpMultiplicador.Efectivo(
            Multiplicador(3m, Ahora, Ahora.AddDays(1)),
            Multiplicador(2m, Ahora, Ahora.AddDays(1), 2, 10),
            (decimal)grinch));
    }

    [Theory]
    [InlineData(20, 2.0, 20)]
    [InlineData(20, 3.0, 40)]
    [InlineData(15, 1.5, 8)]
    [InlineData(10, 1.25, 3)]
    [InlineData(0, 2.0, 0)]
    public void Extra_Multiplier_ReturnsRoundedExtraOverBase(int xpMensaje, double multiplicador, int esperado)
    {
        Assert.Equal(esperado, XpMultiplicador.Extra(xpMensaje, (decimal)multiplicador));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(0.5)]
    public void Extra_MultiplierNotAboveOne_ReturnsZero(double multiplicador)
    {
        Assert.Equal(0, XpMultiplicador.Extra(20, (decimal)multiplicador));
    }

    [Fact]
    public void SeSuperpone_IntersectingRanges_ReturnsTrue()
    {
        MultiplicadorXp existente = Multiplicador(2m, Ahora, Ahora.AddDays(5));

        Assert.True(XpMultiplicador.SeSuperpone(existente, Ahora.AddDays(4), Ahora.AddDays(10)));
    }

    [Fact]
    public void SeSuperpone_ContiguousRanges_ReturnsFalse()
    {
        MultiplicadorXp existente = Multiplicador(2m, Ahora, Ahora.AddDays(5));

        Assert.False(XpMultiplicador.SeSuperpone(existente, Ahora.AddDays(5), Ahora.AddDays(10)));
    }

    [Fact]
    public void Validar_ValidRange_ReturnsNull()
    {
        Assert.Null(XpMultiplicador.Validar(2m, Ahora.AddHours(-1), Ahora.AddHours(1), Ahora));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(0.5)]
    [InlineData(100.5)]
    public void Validar_MultiplierOutOfRange_ReturnsError(double multiplicador)
    {
        Assert.NotNull(XpMultiplicador.Validar((decimal)multiplicador, Ahora, Ahora.AddHours(1), Ahora));
    }

    [Fact]
    public void Validar_EndNotAfterStart_ReturnsError()
    {
        Assert.NotNull(XpMultiplicador.Validar(2m, Ahora.AddHours(2), Ahora.AddHours(2), Ahora));
    }

    [Fact]
    public void Validar_EndAlreadyPassed_ReturnsError()
    {
        Assert.NotNull(XpMultiplicador.Validar(2m, Ahora.AddHours(-2), Ahora.AddHours(-1), Ahora));
    }
}
