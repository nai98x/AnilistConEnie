using System.ComponentModel;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Commands.Slash;

//[TestCommand]
public class Aniversario(IAniversarioClient aniversarioClient, BotConfiguration config, DiscordLogService logService, DiscordBotService discordBotService)
{
    [Command("aniversario")]
    [Description("Obtén tu enlace personal para participar en el aniversario de Añilist")]
    public async Task Participar(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        DiscordGuild guild = ctx.Guild!;
        DiscordMember miembro = ctx.Member!;
        ulong[] rolesAdmin = miembro.Roles.Select(x => x.Id).Where(id => id == config.Roles.KamiSama).ToArray();

        string enlace;
        try
        {
            enlace = await aniversarioClient.ObtenerEnlaceAsync(guild.Id, miembro.Id, miembro.DisplayName, rolesAdmin);
        }
        catch (AniversarioApiException ex)
        {
            await logService.LogException(guild, ex, $"Enlace del aniversario de {miembro.Id}");
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(
                ErrorEmbed.De("El sitio del aniversario no está disponible. Intenta de nuevo en unos minutos.")));
            return;
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Tu enlace está listo",
                Description =
                    "Entra con el botón de abajo, no hace falta iniciar sesión.\n\n" +
                    "Sirve una sola vez y vence en 5 minutos. Si se vence, vuelve a usar el comando.",
                Color = DiscordEmojiHelper.GetColor()
            })
            .AddActionRowComponent(new DiscordLinkButtonComponent(enlace, "Participar")));
    }
}
