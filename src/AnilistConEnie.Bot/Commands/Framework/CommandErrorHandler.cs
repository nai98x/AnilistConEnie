using AnilistConEnie.Bot.Helpers;
using DSharpPlus.Commands;
using DSharpPlus.Commands.EventArgs;
using DSharpPlus.Commands.Exceptions;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Commands.Framework;

public sealed class CommandErrorHandler(DiscordLogService logService)
{
    public async Task HandleAsync(CommandsExtension _, CommandErroredEventArgs args)
    {
        DiscordEmbedBuilder embed;

        if (args.Exception is ChecksFailedException checks)
        {
            string mensaje = string.Join("\n", checks.Errors
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrWhiteSpace(m)));

            embed = ErrorEmbed.De("Sin permiso",
                string.IsNullOrWhiteSpace(mensaje) ? "No tienes permiso para usar este comando." : mensaje);
        }
        else
        {
            embed = ErrorEmbed.De("Ocurrió un error inesperado al ejecutar el comando.");
            if (args.Context.Guild is not null)
                await logService.LogException(args.Context.Guild, args.Exception, $"Comando {args.Context.Command.FullName}", notFoundEsBenigno: false);
        }

        await ResponderAsync(args.Context, embed);
    }

    private static async ValueTask ResponderAsync(CommandContext ctx, DiscordEmbedBuilder embed)
    {
        if (ctx is not SlashCommandContext slash)
            await ctx.RespondAsync(embed);
        else if (slash.Interaction.ResponseState is DiscordInteractionResponseState.Unacknowledged)
            await slash.RespondAsync(embed, ephemeral: true);
        else
            await slash.FollowupAsync(embed, ephemeral: true);
    }
}
