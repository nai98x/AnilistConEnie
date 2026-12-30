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

    [Fact]
    public void Prefijo_UserIdThatStartsAnother_DoesNotMatchOtherUserKeys()
    {
        Assert.False("1234/abc.png".StartsWith(ImagenUsuarioClave.Prefijo(123), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("https://usuarios.example/1/aBc.png")]
    [InlineData("  https://usuarios.example/1/aBc.png ")]
    [InlineData("HTTPS://Usuarios.Example/1/aBc.png")]
    [InlineData("1/aBc.png")]
    public void DesdeEntrada_LinkOrKey_ReturnsKey(string entrada)
    {
        Assert.Equal("1/aBc.png", ImagenUsuarioClave.DesdeEntrada("https://usuarios.example", entrada));
    }

    [Fact]
    public void DesdeEntrada_LinkFromAnotherSite_ReturnsItUnchanged()
    {
        Assert.Equal("https://otro.example/1/abc.png", ImagenUsuarioClave.DesdeEntrada("https://usuarios.example", "https://otro.example/1/abc.png"));
    }

    [Fact]
    public void NombreArchivo_Key_ReturnsNameWithoutUserFolder()
    {
        Assert.Equal("abc.png", ImagenUsuarioClave.NombreArchivo("1/abc.png"));
    }
}
