using System.Globalization;
using DSharpPlus;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Extensions;

// Avatar a mostrar de una persona: el propio del servidor si tiene uno asignado y, si no, su foto de perfil global.
public static class AvatarExtensions
{
    public static string AvatarUrlPreferido(this DiscordMember member) => member.DisplayAvatarUrl;

    public static string AvatarUrlPreferido(this DiscordMember member, MediaFormat formato, ushort tamanio = 1024)
    {
        string? hash = member.GuildAvatarHash;
        if (string.IsNullOrWhiteSpace(hash))
            return member.GetAvatarUrl(formato, tamanio);

        string extension = formato switch
        {
            MediaFormat.Gif => "gif",
            MediaFormat.Jpeg => "jpg",
            MediaFormat.Png => "png",
            MediaFormat.WebP => "webp",
            MediaFormat.Auto => hash.StartsWith("a_") ? "gif" : "png",
            _ => throw new ArgumentOutOfRangeException(nameof(formato))
        };

        return $"https://cdn.discordapp.com/guilds/{member.Guild.Id}/users/{member.Id}/avatars/{hash}.{extension}?size={tamanio.ToString(CultureInfo.InvariantCulture)}";
    }

    public static string AvatarUrlPreferido(this DiscordUser user, DiscordGuild? guild) =>
        ComoMiembro(user, guild)?.AvatarUrlPreferido() ?? user.AvatarUrl;

    public static string AvatarUrlPreferido(this DiscordUser user, DiscordGuild? guild, MediaFormat formato, ushort tamanio = 1024) =>
        ComoMiembro(user, guild)?.AvatarUrlPreferido(formato, tamanio) ?? user.GetAvatarUrl(formato, tamanio);

    private static DiscordMember? ComoMiembro(DiscordUser user, DiscordGuild? guild) =>
        user as DiscordMember
        ?? (guild is not null && guild.Members.TryGetValue(user.Id, out DiscordMember? member) ? member : null);
}
