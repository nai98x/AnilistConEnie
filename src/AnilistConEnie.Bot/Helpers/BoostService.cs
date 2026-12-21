using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using DSharpPlus;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

public class BoostService(BotConfiguration config, XpSettings xpSettings, DiscordLogService logService)
{
    private static readonly DiscordColor ColorBoost = new("#F47FFF");

    // Los tipos por nivel reemplazan al normal cuando ese boost hace subir de nivel al servidor.
    public static bool EsMensajeDeBoost(DiscordMessage message) => message.MessageType
        is DiscordMessageType.UserPremiumGuildSubscription
        or DiscordMessageType.TierOneUserPremiumGuildSubscription
        or DiscordMessageType.TierTwoUserPremiumGuildSubscription
        or DiscordMessageType.TierThreeUserPremiumGuildSubscription;

    public async Task Anunciar(DiscordClient client, DiscordGuild guild, ulong userId)
    {
        try
        {
            DiscordMember member = await guild.GetMemberAsync(userId);
            await guild.Channels[config.Channels.General].SendMessageAsync(await Anuncio(client, member));
        }
        catch (Exception ex) { await logService.LogException(guild, ex, $"Anuncio del boost de {userId}"); }
    }

    public async Task<DiscordMessageBuilder> Anuncio(DiscordClient client, DiscordMember member)
    {
        // withCounts fuerza el pedido a Discord: la caché puede no incluir todavía el boost recién hecho.
        DiscordGuild guild = await client.GetGuildAsync(config.GuildId, withCounts: true);
        int boosts = guild.PremiumSubscriptionCount ?? 0;
        DiscordEmoji worrylove = await DiscordEmojiHelper.GetApplicationEmojiAsync(client, config.Emotes.Bot.Worrylove);

        DiscordContainerComponent container = new(
            components:
            [
                new DiscordSectionComponent(
                    text: "# ¡Tenemos un nuevo Tenshi!\n" +
                          $"{member.Mention} ha boosteado el servidor. ¡Muchas gracias por el apoyo! {worrylove}",
                    accessory: new DiscordThumbnailComponent(member.AvatarUrlPreferido())),

                new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small),

                new DiscordTextDisplayComponent(
                    $"### Beneficios desbloqueados\n{RangoBeneficios.ItemsTenshi(client, config, xpSettings)}"),

                new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small),

                new DiscordTextDisplayComponent(
                    $"Añilist ahora tiene **{boosts} {(boosts == 1 ? "boost" : "boosts")}**")
            ],
            color: ColorBoost);

        return new DiscordMessageBuilder()
            .EnableV2Components()
            .AddContainerComponent(container)
            .AddMention(new UserMention(member.Id));
    }
}
