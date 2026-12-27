using AnilistConEnie.Application.Aniversario;

namespace AnilistConEnie.Application.Tests.Aniversario;

public class EnlaceAniversarioTests
{
    private static readonly Uri Sitio = new("https://aniversario.example");

    [Fact]
    public void EsValido_LoginLinkOnSameOrigin_ReturnsTrue()
    {
        Assert.True(EnlaceAniversario.EsValido(Sitio, "https://aniversario.example/#login=abc-123_XYZ"));
    }

    [Theory]
    [InlineData("http://aniversario.example/#login=abc")]
    [InlineData("https://otro.example/#login=abc")]
    [InlineData("https://aniversario.example.otro.example/#login=abc")]
    [InlineData("https://aniversario.example@otro.example/#login=abc")]
    [InlineData("https://usuario@aniversario.example/#login=abc")]
    [InlineData("https://aniversario.example:8443/#login=abc")]
    public void EsValido_DifferentOrigin_ReturnsFalse(string enlace)
    {
        Assert.False(EnlaceAniversario.EsValido(Sitio, enlace));
    }

    [Theory]
    [InlineData("https://aniversario.example/")]
    [InlineData("https://aniversario.example/#login=")]
    [InlineData("https://aniversario.example/#otro=abc")]
    [InlineData("https://aniversario.example/redirigir#login=abc")]
    [InlineData("https://aniversario.example/?a=b#login=abc")]
    public void EsValido_UnexpectedPathOrFragment_ReturnsFalse(string enlace)
    {
        Assert.False(EnlaceAniversario.EsValido(Sitio, enlace));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/#login=abc")]
    [InlineData("no es un enlace")]
    public void EsValido_NotAnAbsoluteUrl_ReturnsFalse(string? enlace)
    {
        Assert.False(EnlaceAniversario.EsValido(Sitio, enlace));
    }
}
