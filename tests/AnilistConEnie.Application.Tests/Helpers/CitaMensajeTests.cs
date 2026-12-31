using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class CitaMensajeTests
{
    [Theory]
    [InlineData("hola", "> hola")]
    [InlineData("  hola  ", "> hola")]
    [InlineData("hola\nchau", "> hola\n> chau")]
    [InlineData("hola\r\n\n\nchau", "> hola\n> chau")]
    public void Formatear_ShortContent_QuotesEveryNonEmptyLine(string contenido, string esperado) =>
        Assert.Equal(esperado, CitaMensaje.Formatear(contenido, 100));

    [Fact]
    public void Formatear_ExactLength_DoesNotTruncate() =>
        Assert.Equal("> hola", CitaMensaje.Formatear("hola", 4));

    [Theory]
    [InlineData("hola que tal", 10, "> hola que…")]
    [InlineData("hola <:pepe:123456789>", 12, "> hola…")]
    [InlineData("abcdefghij", 5, "> abcd…")]
    [InlineData("abc😂def", 5, "> abc…")]
    public void Formatear_LongContent_TruncatesWithoutSplittingTokens(string contenido, int largo, string esperado) =>
        Assert.Equal(esperado, CitaMensaje.Formatear(contenido, largo));

    [Theory]
    [InlineData("muere ||el protagonista al final||", 25, "> muere ||el protagonista…||")]
    [InlineData("muere ||él|| en el capítulo final", 20, "> muere ||él|| en el…")]
    public void Formatear_TruncatedSpoiler_KeepsItClosed(string contenido, int largo, string esperado) =>
        Assert.Equal(esperado, CitaMensaje.Formatear(contenido, largo));
}
