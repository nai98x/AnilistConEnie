using System.ComponentModel;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.UserCommands;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Commands.ContextMenu;

public class ChallengesUsuario(DiscordBotService discordBotService, ChallengesUsuarioService challengesUsuarioService)
{
    // Mismo motivo que en XpUsuario: llamarlo "Challenges" lo haría chocar con /challenges.
    [Command("challenges_usuario")]
    [DisplayName("Challenges")]
    [SlashCommandTypes(DiscordApplicationCommandType.UserContextMenu)]
    public async Task VerChallenges(UserCommandContext ctx, DiscordUser targetUser)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        if (!ctx.Guild!.Members.TryGetValue(targetUser.Id, out DiscordMember? miembro))
        {
            await ctx.ResponderErrorAsync($"{targetUser.Mention} no se encuentra en el servidor");
            return;
        }

        await challengesUsuarioService.ResponderAsync(ctx, miembro, efimero: true);
    }
}
