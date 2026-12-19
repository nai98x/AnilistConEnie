using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Enum;

namespace AnilistConEnie.Application.Tests.Xp;

public class ColoresRangoTests
{
    private const ulong Basico = 1;
    private const ulong ColorSenpai = 2;
    private const ulong ColorOusama = 3;
    private const ulong OtroRol = 99;

    private static readonly Dictionary<ulong, RangoEnum> RangoPorColor = new()
    {
        [Basico] = RangoEnum.Miembro,
        [ColorSenpai] = RangoEnum.Senpai,
        [ColorOusama] = RangoEnum.Ousama,
    };

    [Fact]
    public void NoMerecidos_ColorAboveRank_ReturnsIt()
    {
        long xp = RangoXp.XpRequerida(RangoEnum.Kouhai);

        Assert.Equal(new[] { ColorSenpai }, ColoresRango.NoMerecidos([ColorSenpai], RangoPorColor, xp));
    }

    [Fact]
    public void NoMerecidos_ColorExactlyAtRank_ReturnsEmpty()
    {
        long xp = RangoXp.XpRequerida(RangoEnum.Senpai);

        Assert.Empty(ColoresRango.NoMerecidos([ColorSenpai], RangoPorColor, xp));
    }

    [Fact]
    public void NoMerecidos_ColorBelowRank_ReturnsEmpty()
    {
        long xp = RangoXp.XpRequerida(RangoEnum.Teiou);

        Assert.Empty(ColoresRango.NoMerecidos([ColorOusama], RangoPorColor, xp));
    }

    [Fact]
    public void NoMerecidos_BasicColorWithoutXp_ReturnsEmpty()
    {
        Assert.Empty(ColoresRango.NoMerecidos([Basico], RangoPorColor, 0));
    }

    [Fact]
    public void NoMerecidos_NonColorRoles_AreIgnored()
    {
        Assert.Empty(ColoresRango.NoMerecidos([OtroRol], RangoPorColor, 0));
    }

    [Fact]
    public void NoMerecidos_SeveralColors_ReturnsOnlyUndeserved()
    {
        long xp = RangoXp.XpRequerida(RangoEnum.Senpai);

        IReadOnlyList<ulong> resultado = ColoresRango.NoMerecidos([Basico, ColorSenpai, ColorOusama, OtroRol], RangoPorColor, xp);

        Assert.Equal(new[] { ColorOusama }, resultado);
    }
}
