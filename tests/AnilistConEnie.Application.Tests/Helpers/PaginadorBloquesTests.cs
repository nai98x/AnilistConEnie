using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class PaginadorBloquesTests
{
    private static BloqueTexto B(string encabezado, int lineas) =>
        new(encabezado, [.. Enumerable.Range(1, lineas).Select(i => $"{encabezado}{i}")]);

    [Fact]
    public void Paginar_BlocksFitInOnePage_SeparatesWithBlankLine()
    {
        List<string> paginas = PaginadorBloques.Paginar([B("A", 1), B("B", 1)], 10);

        Assert.Equal(["A\nA1\n\nB\nB1"], paginas);
    }

    [Fact]
    public void Paginar_BlockDoesNotFitRemainingSpace_StartsNextPage()
    {
        List<string> paginas = PaginadorBloques.Paginar([B("A", 2), B("B", 2)], 5);

        Assert.Equal(["A\nA1\nA2", "B\nB1\nB2"], paginas);
    }

    [Fact]
    public void Paginar_BlockLongerThanPage_SplitsWithContinuationHeader()
    {
        List<string> paginas = PaginadorBloques.Paginar([B("A", 4)], 3);

        Assert.Equal(["A\nA1\nA2", "A (cont.)\nA3\nA4"], paginas);
    }

    [Fact]
    public void Paginar_NoBlocks_ReturnsEmpty()
    {
        Assert.Empty(PaginadorBloques.Paginar([], 5));
    }

    [Fact]
    public void Paginar_PageSizeBelowTwo_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaginadorBloques.Paginar([B("A", 1)], 1));
    }
}
