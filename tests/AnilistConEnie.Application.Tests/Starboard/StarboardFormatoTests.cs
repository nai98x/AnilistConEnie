using AnilistConEnie.Application.Starboard;

namespace AnilistConEnie.Application.Tests.Starboard;

public class StarboardFormatoTests
{
    [Theory]
    [InlineData(5, "⭐ **5** | link")]
    [InlineData(9, "⭐ **9** | link")]
    [InlineData(10, "🌟 **10** | link")]
    [InlineData(20, "💫 **20** | link")]
    [InlineData(30, "✨ **30** | link")]
    public void Encabezado_StarCount_PicksEmojiByTier(int estrellas, string esperado) =>
        Assert.Equal(esperado, StarboardFormato.Encabezado(estrellas, "link"));

    [Fact]
    public void UnirTextos_BlankParts_AreSkipped() =>
        Assert.Equal("hola\n\nchau", StarboardFormato.UnirTextos([" hola ", null, "", "  ", "chau"]));

    [Fact]
    public void UnirTextos_NoText_ReturnsEmpty() =>
        Assert.Equal(string.Empty, StarboardFormato.UnirTextos([null, " "]));

    [Theory]
    [InlineData("hola", 4, "hola")]
    [InlineData("hola que tal", 5, "hola…")]
    public void Descripcion_NoAttachments_OnlyTruncatesText(string texto, int largo, string esperado) =>
        Assert.Equal(esperado, StarboardFormato.Descripcion(texto, [], largo));

    [Fact]
    public void Descripcion_OnlyAttachments_ReturnsThem() =>
        Assert.Equal("a\nb", StarboardFormato.Descripcion(string.Empty, ["a", "b"], 100));

    [Fact]
    public void Descripcion_LongTextWithAttachments_TruncatesTextAndKeepsAttachments()
    {
        string descripcion = StarboardFormato.Descripcion("hola que tal", ["a", "b"], 10);

        Assert.Equal("hola…\n\na\nb", descripcion);
        Assert.Equal(10, descripcion.Length);
    }

    [Fact]
    public void SinEmbeds_OnlyLinks_PutsPlayerNextToAuthor() =>
        Assert.Equal("cabeza\n**Nai** play", StarboardFormato.SinEmbeds("cabeza", null, "Nai", "https://youtu.be/a", "play", 2000));

    [Fact]
    public void SinEmbeds_TextWithLink_QuotesTextWithoutRepeatingPlayer() =>
        Assert.Equal("cabeza\nresp\n**Nai**\n>>> miren https://youtu.be/a",
            StarboardFormato.SinEmbeds("cabeza", "resp", "Nai", "miren https://youtu.be/a", "play", 2000));

    [Fact]
    public void SinEmbeds_LongText_TruncatesAndAddsPlayer()
    {
        string mensaje = StarboardFormato.SinEmbeds("cabeza", null, "Nai", string.Join(' ', Enumerable.Repeat("hola", 500)) + " https://youtu.be/a", "play", 2000);

        Assert.True(mensaje.Length <= 2000);
        Assert.EndsWith("…\nplay", mensaje);
    }

    [Theory]
    [InlineData("", "-# Respondiendo a [Nai](link)")]
    [InlineData("hola\n\nche https://a.com", "-# Respondiendo a [Nai](link): hola che")]
    [InlineData("hola que tal", "-# Respondiendo a [Nai](link): hola…")]
    public void Respuesta_Text_FitsInOneLineWithoutLinks(string texto, string esperado) =>
        Assert.Equal(esperado, StarboardFormato.Respuesta("Nai", "link", texto, 8));

    [Theory]
    [InlineData("Shirokusan#4862", "Shirokusan", false)]
    [InlineData("Cabo#0000 🤖", "Cabo 🤖", false)]
    [InlineData("Replying to Tomi", "Tomi", true)]
    [InlineData("Respondiendo a Nai#1234", "Nai", true)]
    [InlineData("Nai #1", "Nai #1", false)]
    [InlineData(null, "", false)]
    public void AutorExterno_Name_SplitsPrefixAndDiscriminator(string? autor, string nombre, bool esRespondido) =>
        Assert.Equal((nombre, esRespondido), StarboardFormato.AutorExterno(autor));

    [Fact]
    public void SinEmbeds_VideoOnlyInReply_KeepsLinkOnlyText() =>
        Assert.Equal("cabeza\nresp\n**Nai**\n>>> https://anilist.co", StarboardFormato.SinEmbeds("cabeza", "resp", "Nai", "https://anilist.co", null, 2000));

    [Theory]
    [InlineData("", "*(imagen, video o link)*")]
    [InlineData("https://tenor.com/view/a ||https://youtu.be/b||", "*(imagen, video o link)*")]
    [InlineData("# Título\n\n> cita\n-# chico https://youtu.be/b", "Título cita chico")]
    [InlineData("#hashtag - sigue igual", "#hashtag - sigue igual")]
    [InlineData("Anime: [Megumin](https://anilist.co/anime/1) listo", "Anime: Megumin listo")]
    [InlineData("una frase demasiado larga para entrar", "una frase demasiado larga…")]
    public void Resumen_Text_ReturnsSinglePlainLine(string texto, string esperado) =>
        Assert.Equal(esperado, StarboardFormato.Resumen(texto, 30));
}
