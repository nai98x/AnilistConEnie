using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class PaginadorBloquesTests
{
    private static BloqueTexto B(string encabezado, int lineas) =>
        new(encabezado, [.. Enumerable.Range(1, lineas).Select(i => $"{encabezado}{i}")]);

    [Fact]
    public void Paginar_BlocksFitExactlyInOnePage_SeparatesWithBlankLine()
    {
        List<string> paginas = PaginadorBloques.Paginar([B("A", 1), B("B", 1)], 10);

        Assert.Equal(["A\nA1\n\nB\nB1"], paginas);
    }

    [Fact]
    public void Paginar_BlockDoesNotFitRemainingSpace_FillsPageAndContinues()
    {
        List<string> paginas = PaginadorBloques.Paginar([B("A", 1), B("B", 2)], 12);

        Assert.Equal(["A\nA1\n\nB\nB1", "B (cont.)\nB2"], paginas);
    }

    [Fact]
    public void Paginar_HeaderWouldBeLeftWithoutLines_StartsNextPage()
    {
        List<string> paginas = PaginadorBloques.Paginar([B("A", 1), B("B", 1)], 9);

        Assert.Equal(["A\nA1", "B\nB1"], paginas);
    }

    [Fact]
    public void Paginar_BlockLongerThanPage_SplitsWithContinuationHeader()
    {
        List<string> paginas = PaginadorBloques.Paginar([B("A", 5)], 15);

        Assert.Equal(["A\nA1\nA2\nA3\nA4", "A (cont.)\nA5"], paginas);
    }

    [Fact]
    public void Paginar_NoBlocks_ReturnsEmpty()
    {
        Assert.Empty(PaginadorBloques.Paginar([], 5));
    }

    [Fact]
    public void Paginar_PageSizeBelowOne_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaginadorBloques.Paginar([B("A", 1)], 0));
    }
}
