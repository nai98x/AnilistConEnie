using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Triggers;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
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
    AntiSpamSettings antiSpamSettings,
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
        {
            try
            {
                await args.Message.CreateReactionAsync(emoteModeState.Emote!);
            }
            catch (Exception ex) { await logService.LogException(args.Guild, ex, "Reacción de YepMode"); }
        }
        #endregion

        #region Automute hacked accounts
        if (!args.Author.IsBot && (!discordBotService.Debug || (discordBotService.Debug && args.Author.Id == config.OwnerId)))
        {
            hackedAccountState.AddRecentUserMessage(args.Author.Id, args.Message);

            if (hackedAccountState.IsHackedAccount(args.Author.Id)
                && args.Guild.Members.TryGetValue(args.Author.Id, out DiscordMember? member)
                && member.Roles.All(x => x.Id != config.Roles.KamiSama))
            {
                IReadOnlyList<DiscordMessage> mensajes = hackedAccountState.TakeRecentUserMessages(args.Author.Id);
                if (mensajes.Count > 0)
                    await SilenciarCuentaHackeada(args.Guild, member, mensajes);
            }
        }
        #endregion

        #region Triggers
        if (!discordBotService.Debug && !args.Author.IsBot && !string.IsNullOrEmpty(args.Message.Content) && args.Channel.Id != config.Channels.ConfigBots)
        {
            IReadOnlyDictionary<string, Trigger> triggers = triggersState.GetActiveTriggers();
            string? apodo = args.Guild.Members.TryGetValue(args.Author.Id, out DiscordMember? miembro) ? miembro.Nickname : null;
            string?[] nombresAutor = [apodo, args.Author.GlobalName, args.Author.Username];

            foreach (Trigger trigger in TriggerMatcher.Aplicables(args.Message.Content, nombresAutor, triggers))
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

                try
                {
                    await args.Message.RespondAsync(messageBuilder);
                }
                catch (Exception ex) { await logService.LogException(args.Guild, ex, "Respuesta de trigger"); }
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

    private async Task SilenciarCuentaHackeada(DiscordGuild guild, DiscordMember member, IReadOnlyList<DiscordMessage> mensajes)
    {
        const string motivo = "Mute automático por posible cuenta hackeada";

        DateTimeOffset hasta = DateTimeOffset.UtcNow.AddMinutes(antiSpamSettings.MuteMinutos);
        bool silenciado = await logService.IntentarAsync(guild, "Cuenta hackeada - mute", () => member.TimeoutAsync(hasta, motivo));

        int borrados = 0;
        foreach (DiscordMessage mensaje in mensajes)
        {
            try
            {
                await mensaje.DeleteAsync(motivo);
                borrados++;
            }
            catch (NotFoundException) { borrados++; }
            catch (Exception ex) { await logService.LogException(guild, ex, "Cuenta hackeada - borrar mensaje"); }
        }

        await logService.IntentarAsync(guild, "Cuenta hackeada - aviso a moderación",
            () => logService.AvisarCuentaHackeada(guild, member, mensajes, borrados, silenciado ? hasta : null));
    }
}
