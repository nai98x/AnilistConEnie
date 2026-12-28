using System.ComponentModel;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Commands.Slash;

//[TestCommand]
public class Aniversario(AniversarioService aniversarioService, DiscordBotService discordBotService)
{
    [Command("aniversario")]
    [Description("Obtén tu enlace personal para participar en el aniversario de Añilist")]
    public async Task Participar(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        string? enlace = await aniversarioService.ObtenerEnlaceAsync(ctx.Member!);
        if (enlace is null)
        {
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
