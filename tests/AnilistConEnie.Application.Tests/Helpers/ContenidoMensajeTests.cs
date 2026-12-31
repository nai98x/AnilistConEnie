using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class ContenidoMensajeTests
{
    [Theory]
    [InlineData("<:pepe:123456789>")]
    [InlineData("<a:pepe:123456789>")]
    [InlineData("<@198212314892075009>")]
    public void CuentaComoActividad_SingleAngleBracketToken_ReturnsFalse(string contenido) =>
        Assert.False(ContenidoMensaje.CuentaComoActividad(contenido));

    [Theory]
    [InlineData("hola")]
    [InlineData("<:pepe:123456789> jajaja")]
    [InlineData("<:pepe:123456789> <:pepe:123456789>")]
    [InlineData("😂")]
    [InlineData("")]
    public void CuentaComoActividad_OtherContent_ReturnsTrue(string contenido) =>
        Assert.True(ContenidoMensaje.CuentaComoActividad(contenido));

    [Theory]
    [InlineData("hola que tal", 3)]
    [InlineData("jajaja", 1)]
    [InlineData("", 0)]
    [InlineData("a la de ya", 3)]
    [InlineData("a e y o", 0)]
    [InlineData("sí no ok", 3)]
    [InlineData("¡¡¡Hola!!! ¿qué? tal...", 3)]
    [InlineData("  hola\n\tque   tal  ", 3)]
    [InlineData("x-men a1b2c 123", 2)]
    [InlineData("こんにちは 世界です", 2)]
    public void ContarPalabras_PlainText_CountsWordsWithAtLeastTwoLetters(string contenido, int esperado) =>
        Assert.Equal(esperado, ContenidoMensaje.ContarPalabras(contenido));

    [Theory]
    [InlineData("<:pepega:123456789> <a:pepedance:987654321> <:kekw:111>", 0)]
    [InlineData("hola <:pepega:123456789> que <a:pepedance:987654321> tal", 3)]
    [InlineData("hola<:pepega:123456789>tal", 2)]
    [InlineData(":pepega: :kekw: :sadge:", 0)]
    [InlineData("😂😂😂 🤣🤣🤣 💀💀💀", 0)]
    [InlineData("<@198212314892075009> <#123456789> <@&987654321>", 0)]
    [InlineData("hola <@198212314892075009> como andas", 3)]
    [InlineData("<t:1700000000:R> ya llega", 2)]
    public void ContarPalabras_WithEmotesOrMentions_IgnoresThem(string contenido, int esperado) =>
        Assert.Equal(esperado, ContenidoMensaje.ContarPalabras(contenido));

    [Theory]
    [InlineData("hola que tal", 3, true)]
    [InlineData("hola que", 3, false)]
    [InlineData("hola <:pepega:123> <:kekw:456>", 3, false)]
    [InlineData("hola", 0, true)]
    [InlineData("", 1, false)]
    public void AlcanzaMinimoPalabras_GivenMinimum_ReturnsExpected(string contenido, int minimo, bool esperado) =>
        Assert.Equal(esperado, ContenidoMensaje.AlcanzaMinimoPalabras(contenido, minimo));

    [Theory]
    [InlineData("chau", true)]
    [InlineData("?", true)]
    [InlineData("<3", true)]
    [InlineData("^^", true)]
    [InlineData("7", true)]
    [InlineData("miren esto https://tenor.com/view/gato-123", true)]
    [InlineData("<:pepega:123456789> jajaja", true)]
    [InlineData("https://tenor.com/view/gato-123", false)]
    [InlineData("<https://anilist.co/anime/1> HTTPS://anilist.co", false)]
    [InlineData("<:pepega:123456789> <@198212314892075009>", false)]
    [InlineData("😂😂", false)]
    [InlineData("❤️", false)]
    [InlineData(":pepega:", false)]
    [InlineData("", false)]
    public void TieneTexto_GivenContent_ReturnsExpected(string contenido, bool esperado) =>
        Assert.Equal(esperado, ContenidoMensaje.TieneTexto(contenido));
}
