using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using DSharpPlus;
using DSharpPlus.EventArgs;

namespace AnilistConEnie.Bot.Events.Handlers;

public class MessageReactionRemovedHandler(
    DiscordBotService discordBotService,
    StarboardService starboardService,
    BotConfiguration config)
{
    public async Task Handle(DiscordClient client, MessageReactionRemovedEventArgs args)
    {
        if (args.Guild?.Id != config.GuildId) return;

        #region Starboard
        if (!discordBotService.Debug && StarboardService.EsEstrella(args.Emoji))
            await starboardService.Actualizar(client, args.Guild, args.Message.ChannelId, args.Message.Id);
        #endregion
    }
}
