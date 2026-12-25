using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class LogRedactorTests
{
    [Theory]
    [InlineData("token")]
    [InlineData("AniListToken")]
    [InlineData("password")]
    [InlineData("Contraseña")]
    [InlineData("contrasena")]
    [InlineData("clave")]
    [InlineData("apiKey")]
    [InlineData("ClientSecret")]
    public void RedactarValor_SensitiveName_ReturnsRedacted(string nombre)
    {
        Assert.Equal("***", LogRedactor.RedactarValor(nombre, "valor-secreto"));
    }

    [Theory]
    [InlineData("usuario")]
    [InlineData("cantidad")]
    [InlineData("mensaje")]
    public void RedactarValor_NonSensitiveName_ReturnsOriginalValue(string nombre)
    {
        Assert.Equal("hola", LogRedactor.RedactarValor(nombre, "hola"));
    }

    [Fact]
    public void RedactarValor_EmptyOrNullValue_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, LogRedactor.RedactarValor("token", null));
        Assert.Equal(string.Empty, LogRedactor.RedactarValor("token", ""));
    }

    [Theory]
    [InlineData("https://discord.com/api/v10/webhooks/123/abc-DEF_1", "https://discord.com/api/v10/webhooks/123/***")]
    [InlineData("https://discord.com/api/v10/webhooks/123/abc?wait=true", "https://discord.com/api/v10/webhooks/123/***?wait=true")]
    [InlineData("https://discord.com/api/v10/webhooks/123/abc/messages/@original", "https://discord.com/api/v10/webhooks/123/***/messages/@original")]
    [InlineData("https://discord.com/api/v10/interactions/123/abc/callback", "https://discord.com/api/v10/interactions/123/***/callback")]
    public void RedactarUrlDiscord_UrlWithToken_HidesToken(string url, string esperado)
    {
        Assert.Equal(esperado, LogRedactor.RedactarUrlDiscord(url));
    }

    [Theory]
    [InlineData("https://discord.com/api/v10/webhooks/123")]
    [InlineData("https://discord.com/api/v10/channels/123/messages/456")]
    [InlineData("https://graphql.anilist.co/")]
    public void RedactarUrlDiscord_UrlWithoutToken_Unchanged(string url)
    {
        Assert.Equal(url, LogRedactor.RedactarUrlDiscord(url));
    }
}
