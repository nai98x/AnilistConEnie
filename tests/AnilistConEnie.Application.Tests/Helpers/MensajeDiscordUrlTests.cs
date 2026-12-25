using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class MensajeDiscordUrlTests
{
    [Theory]
    [InlineData("https://discord.com/channels/1/2/3")]
    [InlineData("  https://discord.com/channels/1/2/3/  ")]
    [InlineData("https://ptb.discord.com/channels/1/2/3")]
    [InlineData("https://canary.discord.com/channels/1/2/3")]
    [InlineData("https://discordapp.com/channels/1/2/3")]
    public void TryParse_MessageLink_ReturnsIds(string url)
    {
        Assert.True(MensajeDiscordUrl.TryParse(url, out ulong guildId, out ulong canalId, out ulong mensajeId));
        Assert.Equal((1UL, 2UL, 3UL), (guildId, canalId, mensajeId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("3")]
    [InlineData("https://discord.com/channels/1/2")]
    [InlineData("https://discord.com/channels/@me/2/3")]
    [InlineData("https://otro.com/channels/1/2/3")]
    [InlineData("https://discord.com/channels/1/2/99999999999999999999999")]
    public void TryParse_NotAMessageLink_ReturnsFalse(string? url)
    {
        Assert.False(MensajeDiscordUrl.TryParse(url, out _, out _, out _));
    }
}
