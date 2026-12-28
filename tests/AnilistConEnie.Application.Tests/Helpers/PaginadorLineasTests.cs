using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class PaginadorLineasTests
{
    [Fact]
    public void Paginar_FitsExactlyInCharacters_ReturnsOnePage()
    {
        Assert.Equal(["aa\nbb"], PaginadorLineas.Paginar(["aa", "bb"], 5, 10));
    }

    [Fact]
    public void Paginar_ExceedsCharacters_SplitsBetweenLines()
    {
        Assert.Equal(["aa\nbb", "cc"], PaginadorLineas.Paginar(["aa", "bb", "cc"], 7, 10));
    }

    [Fact]
    public void Paginar_ExceedsMaxLines_StartsNextPage()
    {
        Assert.Equal(["a\nb", "c"], PaginadorLineas.Paginar(["a", "b", "c"], 100, 2));
    }

    [Fact]
    public void Paginar_LineLongerThanPage_KeepsLineWhole()
    {
        Assert.Equal(["a", "bbbbbb", "c"], PaginadorLineas.Paginar(["a", "bbbbbb", "c"], 4, 10));
    }

    [Fact]
    public void Paginar_NoLines_ReturnsEmpty()
    {
        Assert.Empty(PaginadorLineas.Paginar([], 5, 5));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Paginar_LimitBelowOne_Throws(int caracteres, int maxLineas)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaginadorLineas.Paginar(["a"], caracteres, maxLineas));
    }
}
