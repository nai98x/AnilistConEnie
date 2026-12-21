using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Triggers;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Exceptions;

namespace AnilistConEnie.Bot.Events.Handlers;

public class MessageCreatedHandler(
    DiscordBotService discordBotService,
    MemberActivityState memberActivityState,
    EmoteModeState emoteModeState,
    HackedAccountState hackedAccountState,
    TriggersState triggersState,
    BotConfiguration config,
    XpSettings xpSettings,
    DiscordLogService logService,
    GuildMaintenanceService guildMaintenanceService,
    BoostService boostService,
    IIntercambiosRepostRepository intercambiosRepostRepository,
    IMensajesDiariosRepository mensajesDiariosRepository)
{
    public async Task Handle(DiscordClient client, MessageCreatedEventArgs args)
    {
        if (args.Guild.Id != config.GuildId) return;

        #region Deteccion de usuarios activos en el servidor
        if (!args.Author.IsBot && !discordBotService.Debug)
        {
            try
            {
                await memberActivityState.AddDailyActiveUser(args.Author.Id, client.Guilds[config.GuildId]);
            }
            catch (Exception ex) { await logService.LogException(args.Guild, ex, "Registro de actividad diaria"); }
        }
        #endregion

        #region Detección de mensajes con solo emojis para dar XP
        List<ulong> canalesSinXp =
        [
            config.Channels.ConfigBots,
            config.Channels.Tsuma,
            config.Channels.Mudae,
            config.Channels.ComandosCanal,
            config.Channels.ComandosForo
        ];

        DiscordChannel canal = args.Channel is DiscordThreadChannel ? args.Channel.Parent : args.Channel;
        ulong canalId = canal.Id;
        bool cuentaComoActividad = !args.Author.IsBot
            && !discordBotService.Debug
            && !canalesSinXp.Contains(canalId)
            && ContenidoMensaje.CuentaComoActividad(args.Message.Content);

        Telemetria.RegistrarMensaje(args.Author.IsBot, cuentaComoActividad, canal.Name);

        if (cuentaComoActividad && ContenidoMensaje.AlcanzaMinimoPalabras(args.Message.Content, xpSettings.MinimoPalabras))
            await guildMaintenanceService.GrantXpPorMensaje(args.Guild, args.Author.Id);
        #endregion

        #region Conteo de mensajes diarios por canal
        if (cuentaComoActividad)
        {
            try
            {
                await mensajesDiariosRepository.Incrementar(args.Author.Id, canalId, DateOnly.FromDateTime(RelojServidor.Hoy));
            }
            catch (Exception ex) { await logService.LogException(args.Guild, ex, "Conteo de mensajes diarios"); }
        }
        #endregion

        #region Anuncio de boosts
        if (!discordBotService.Debug && BoostService.EsMensajeDeBoost(args.Message))
            await boostService.Anunciar(client, args.Guild, args.Author.Id);
        #endregion

        #region YepMode
        if (emoteModeState.YepMode && args.Channel.Id == config.Channels.General)
            await args.Message.CreateReactionAsync(emoteModeState.Emote!);
        #endregion

        #region Autokick hacked accounts
        if (!args.Author.IsBot && (!discordBotService.Debug || (discordBotService.Debug && args.Author.Id == config.OwnerId)))
        {
            hackedAccountState.AddRecentUserMessage(args.Author.Id, args.Message);

            if (hackedAccountState.IsHackedAccount(args.Author.Id)
                && args.Guild.Members.TryGetValue(args.Author.Id, out DiscordMember? member)
                && member.Roles.All(x => x.Id != config.Roles.KamiSama))
            {
                const string motivo = "Kick automático por cuenta hackeada";

                foreach (DiscordMessage mensaje in hackedAccountState.TakeRecentUserMessages(args.Author.Id))
                {
                    try { await mensaje.DeleteAsync(motivo); }
                    catch (NotFoundException) { }
                    catch (Exception ex) { _ = logService.LogException(args.Guild, ex, "Autokick cuenta hackeada - borrar mensaje"); }
                }

                await member.RemoveAsync(motivo);
            }
        }
        #endregion

        #region Triggers
        if ((!args.Author.IsBot && !string.IsNullOrEmpty(args.Message.Content) && args.Channel.Id != config.Channels.ConfigBots && !discordBotService.Debug)
            || (discordBotService.Debug && args.Message.Author?.Id == config.OwnerId))
        {
            IReadOnlyDictionary<string, Trigger> triggers = triggersState.GetActiveTriggers();

            foreach (Trigger trigger in TriggerMatcher.Aplicables(args.Message.Content, triggers))
            {
                DiscordMessageBuilder messageBuilder = new DiscordMessageBuilder().WithAllowedMentions(Mentions.None);

                if (!string.IsNullOrEmpty(trigger.Texto))
                    messageBuilder.WithContent(trigger.Texto);

                if (!string.IsNullOrEmpty(trigger.ImageUrl))
                    messageBuilder.AddEmbed(
                        new DiscordEmbedBuilder()
                            .WithImageUrl(trigger.ImageUrl)
                            .WithColor(DiscordEmojiHelper.GetColor())
                            .Build()
                    );

                await args.Message.RespondAsync(messageBuilder);
            }
        }
        #endregion

        #region Intercambios Repost
        if (!discordBotService.Debug && args.Channel.ParentId == config.Channels.Intercambios.Reviews)
        {
            DiscordThreadChannel? forumPost = args.Channel as DiscordThreadChannel;
            DiscordMember? autor = args.Message.Author as DiscordMember;
            List<DiscordAttachment> images = args.Message.Attachments.Where(x => x.MediaType?.StartsWith("image/") == true).Take(5).ToList();
            DiscordMessageBuilder messageBuilder = new DiscordMessageBuilder().WithContent($"{args.Message.JumpLink}");
            DiscordEmbedBuilder embed = new DiscordEmbedBuilder()
                .WithDescription(args.Message.Content)
                .WithAuthor(autor?.DisplayName, iconUrl: autor?.AvatarUrlPreferido())
                .WithColor(DiscordColor.Green);

            if (images.Count > 0)
            {
                bool first = true;
                foreach (DiscordAttachment image in images)
                {
                    if (first)
                    {
                        embed.ImageUrl = image.Url;
                        messageBuilder.AddEmbed(embed);
                        first = false;
                    }
                    else
                    {
                        messageBuilder.AddEmbed(new DiscordEmbedBuilder().WithImageUrl(image.Url!));
                    }
                }
            }
            else
            {
                messageBuilder.AddEmbed(embed);
            }

            Dictionary<string, ulong> tagChannelMap = new()
            {
                ["anime"]   = config.Channels.Intercambios.Anime,
                ["manga"]   = config.Channels.Intercambios.Manga,
                ["pelis"]   = config.Channels.Intercambios.Pelis,
                ["series"]  = config.Channels.Intercambios.Series,
                ["música"]  = config.Channels.Intercambios.Musica,
                ["fanarts"] = config.Channels.Intercambios.Fanarts,
            };

            foreach ((string tagName, ulong channelId) in tagChannelMap)
            {
                if (!forumPost!.AppliedTags.Any(x => x.Name.ToLowerInvariant() == tagName)) continue;

                DiscordChannel repostChannel = args.Guild.Channels[channelId];
                DiscordMessage msgRepost = await repostChannel.SendMessageAsync(messageBuilder);
                await intercambiosRepostRepository.SetMensaje(args.Message.ChannelId, args.Message.Id, msgRepost.ChannelId, msgRepost.Id);
            }
        }
        #endregion
    }
}
