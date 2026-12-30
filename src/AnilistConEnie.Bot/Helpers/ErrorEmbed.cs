using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

public static class ErrorEmbed
{
    public static DiscordEmbedBuilder De(string descripcion) => De("Error", descripcion);

    public static DiscordEmbedBuilder De(string titulo, string descripcion) =>
        new()
        {
            Title = titulo,
            Description = descripcion,
            Color = DiscordColor.Red
        };
}
