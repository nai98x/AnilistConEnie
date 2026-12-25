using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.MessageCommands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using Microsoft.Extensions.Logging;

namespace AnilistConEnie.Bot.Commands.ContextMenu;

public class Traducir(
    IHttpClientFactory httpClientFactory,
    DiscordBotService discordBotService,
    TraduccionSettings traduccionSettings,
    ILogger<Traducir> logger)
{
    // Los embeds de un mensaje no pueden sumar más de 6000 caracteres entre todos.
    private const int MaxOriginal = 1500;
    private const int MaxTraduccion = 4000;

    [Command("Traducir")]
    [SlashCommandTypes(DiscordApplicationCommandType.MessageContextMenu)]
    public async Task TraducirMensaje(MessageCommandContext ctx, DiscordMessage targetMessage)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        string original = TextoDe(targetMessage);
        if (string.IsNullOrWhiteSpace(original))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("Ese mensaje no tiene texto para traducir.")));
            return;
        }

        HttpClient client = httpClientFactory.CreateClient();
        string translated;
        try
        {
            translated = await TranslationHelper.TranslateAsync(client, traduccionSettings.Url, original, "auto", "es");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo traducir el mensaje {MessageId}", targetMessage.Id);
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("El traductor no está disponible en este momento. Intenta de nuevo más tarde.")));
            return;
        }

        if (string.Equals(translated.Trim(), original.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Sin cambios")
                .WithDescription("El mensaje ya está en español o no hay nada que traducir.")
                .WithColor(DiscordColor.Yellow)));
            return;
        }

        DiscordEmbedBuilder embedOriginal = new DiscordEmbedBuilder()
            .WithTitle("Mensaje original")
            .WithUrl(targetMessage.JumpLink.ToString())
            .WithDescription(StringHelper.Recortar(original, MaxOriginal));

        if (targetMessage.Author is { } autor)
        {
            string nombre = ctx.Guild!.Members.TryGetValue(autor.Id, out DiscordMember? miembro) ? miembro.DisplayName : autor.GlobalName ?? autor.Username;
            embedOriginal.WithAuthor(nombre, null, autor.AvatarUrlPreferido(ctx.Guild));
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .AddEmbed(embedOriginal)
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Traducción")
                .WithDescription(StringHelper.Recortar(translated, MaxTraduccion))
                .WithColor(DiscordColor.Green)));
    }

    private static string TextoDe(DiscordMessage mensaje)
    {
        if (!string.IsNullOrWhiteSpace(mensaje.Content)) return mensaje.Content;

        DiscordMessageSnapshotContent? reenviado = mensaje.MessageSnapshots?.FirstOrDefault()?.Message;
        if (!string.IsNullOrWhiteSpace(reenviado?.Content)) return reenviado.Content;

        IEnumerable<DiscordEmbed> embeds = (mensaje.Embeds ?? []).Concat(reenviado?.Embeds ?? []);
        return string.Join("\n\n", embeds
            .SelectMany(x => new[] { x.Title, x.Description })
            .Where(x => !string.IsNullOrWhiteSpace(x)));
    }
}
