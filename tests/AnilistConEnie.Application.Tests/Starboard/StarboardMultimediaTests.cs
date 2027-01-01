using AnilistConEnie.Application.Starboard;

namespace AnilistConEnie.Application.Tests.Starboard;

public class StarboardMultimediaTests
{
    [Theory]
    [InlineData("https://media.tenor.com/uQA7IL2egswAAAAe/lets-party-hug.png", "https://media.tenor.com/uQA7IL2egswAAAAC/lets-party-hug.gif")]
    [InlineData("https://media1.tenor.com/m/2Vn2qTf1cYoAAAAe/moon-knight.png", "https://media1.tenor.com/m/2Vn2qTf1cYoAAAAC/moon-knight.gif")]
    public void GifDeTenor_StaticThumbnail_ReturnsAnimatedGif(string miniatura, string esperado) =>
        Assert.Equal(esperado, StarboardMultimedia.GifDeTenor(miniatura));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://i.ytimg.com/vi/I0tZmujx5BM/maxresdefault.jpg")]
    [InlineData("https://media.tenor.com/corto/a.png")]
    public void GifDeTenor_OtherUrl_ReturnsNull(string? miniatura) =>
        Assert.Null(StarboardMultimedia.GifDeTenor(miniatura));

    [Theory]
    [InlineData("https://youtu.be/I0tZmujx5BM?si=qe", true)]
    [InlineData("||https://youtu.be/a|| https://youtu.be/b", true)]
    [InlineData("miren https://youtu.be/a", false)]
    [InlineData("[video](https://youtu.be/a)", false)]
    [InlineData("", false)]
    public void EsSoloLinks_Text_DetectsOnlyLinks(string texto, bool esperado) =>
        Assert.Equal(esperado, StarboardMultimedia.EsSoloLinks(texto));

    [Fact]
    public void Reproductor_SeveralVideos_JoinsMaskedLinks() =>
        Assert.Equal("▶️ [YouTube](https://a) · [Video](https://b)",
            StarboardMultimedia.Reproductor([("https://a", "YouTube"), ("https://b", null)], conSpoiler: false));

    [Fact]
    public void Reproductor_WithSpoiler_HidesLinks() =>
        Assert.Equal("▶️ ||[YouTube](https://a)||", StarboardMultimedia.Reproductor([("https://a", "YouTube")], conSpoiler: true));

    [Fact]
    public void ArchivosPegados_DiscordLinks_ReturnsOnlyPlayableOnes() =>
        Assert.Equal(
            ["https://cdn.discordapp.com/attachments/1/2/a.mp4", "https://media.discordapp.net/attachments/1/3/b.ogg?ex=1&hm=2"],
            StarboardMultimedia.ArchivosPegados(
                "miren https://cdn.discordapp.com/attachments/1/2/a.mp4 ||https://media.discordapp.net/attachments/1/3/b.ogg?ex=1&hm=2|| " +
                "https://cdn.discordapp.com/attachments/1/4/c.png https://youtu.be/a https://cdn.discordapp.com/attachments/1/2/a.mp4"));
}
