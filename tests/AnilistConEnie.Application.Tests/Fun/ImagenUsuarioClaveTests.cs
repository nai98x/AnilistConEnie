using AnilistConEnie.Application.Fun;

namespace AnilistConEnie.Application.Tests.Fun;

public class ImagenUsuarioClaveTests
{
    [Fact]
    public void Nueva_UserAndExtension_ReturnsKeyUnderUserFolder()
    {
        Assert.Matches("^123456789012345678/[A-Za-z0-9]{10}\\.png$", ImagenUsuarioClave.Nueva(123456789012345678, "png"));
    }

    [Fact]
    public void Nueva_CalledTwice_ReturnsDifferentKeys()
    {
        Assert.NotEqual(ImagenUsuarioClave.Nueva(1, "png"), ImagenUsuarioClave.Nueva(1, "png"));
    }

    [Theory]
    [InlineData("https://usuarios.example")]
    [InlineData("https://usuarios.example/")]
    public void Url_BaseWithOrWithoutTrailingSlash_ReturnsLink(string urlBase)
    {
        Assert.Equal("https://usuarios.example/1/abc.png", ImagenUsuarioClave.Url(urlBase, "1/abc.png"));
    }
}
