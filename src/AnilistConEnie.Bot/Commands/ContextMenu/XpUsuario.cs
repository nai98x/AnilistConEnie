using System.ComponentModel;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.UserCommands;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Commands.ContextMenu;

public class XpUsuario(DiscordBotService discordBotService, XpRankService xpRankService)
{
    // DSharpPlus mapea los comandos por nombre normalizado: llamarlo "XP" lo haría chocar con /xp.
    [Command("xp_usuario")]
    [DisplayName("XP")]
    [SlashCommandTypes(DiscordApplicationCommandType.UserContextMenu)]
    public async Task VerXp(UserCommandContext ctx, DiscordUser targetUser)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await xpRankService.ResponderAsync(ctx, targetUser, efimero: true);
    }
}
