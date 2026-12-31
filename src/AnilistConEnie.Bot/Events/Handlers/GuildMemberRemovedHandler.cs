using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Domain.Interfaces.Repositories;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;

namespace AnilistConEnie.Bot.Events.Handlers;

public class GuildMemberRemovedHandler(
    DiscordBotService discordBotService,
    BotConfiguration config,
    ImagenesSettings imagenes,
    DespedidaSettings despedidaSettings,
    RangoRoles rangoRoles,
    DiscordLogService logService,
    UltimoMensajeService ultimoMensajeService,
    IUsuariosRepository usuariosRepository,
    IXpUsuariosRepository xpUsuariosRepository)
{
    public async Task Handle(DiscordClient client, GuildMemberRemovedEventArgs args)
    {
        if (args.Guild.Id != config.GuildId) return;
        
        if (!args.Member.IsBot && !discordBotService.Debug)
        {
            UserXp rank = await xpUsuariosRepository.Obtener(args.Member.Id) ?? new UserXp();

            // En paralelo: la búsqueda del último mensaje tarda y no tiene que demorar la baja del usuario.
            Task despedida = Despedir(client, args.Guild, args.Member, rank);

            #region Log de miembros
            UsuarioAnilist? usuario = await usuariosRepository.GetPerfil(args.Member.Id);
            if (usuario != null)
            {
                try
                {
                    await logService.BorrarMensajeUsuarioAnilist(args.Guild, usuario.MessageId);
                }
                catch (Exception ex) { await logService.LogException(args.Guild, ex, $"Borrar mensaje de perfil de {args.Member.Id}"); }

                await usuariosRepository.Desvincular(args.Member.Id);
                await logService.GrabarLogUsuarioOutAnilist(args.Guild, args.Member, usuario, rank);
            }
            #endregion

            await despedida;
        }
    }

    private async Task Despedir(DiscordClient client, DiscordGuild guild, DiscordMember member, UserXp rank)
    {
        try
        {
            if (member.Roles.All(x => x.Id != config.Roles.Miembro)) return;
            if (rank.Total <= RangoXp.XpRequerida(RangoEnum.Casual)) return;

            DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(client, config.Emotes.Bot.UmaPoints);
            DiscordEmoji worrysad = await DiscordEmojiHelper.GetApplicationEmojiAsync(client, config.Emotes.Bot.Worrysad);
            DiscordEmoji o7 = await DiscordEmojiHelper.GetApplicationEmojiAsync(client, config.Emotes.Bot.O7);
            DiscordRole role = rangoRoles.GetRoleByXp(guild, rank.Total);

            string descripcion = $"**{member.DisplayName}** se fue del servidor {worrysad}, tenía {rank.Total} {umaPoints} y era rango {role.Mention} {o7}";
            if (await BuscarUltimoMensaje(guild, member) is { } ultimo)
                descripcion += $"\n\nSu [último mensaje](https://discord.com/channels/{guild.Id}/{ultimo.CanalId}/{ultimo.Id}) fue en <#{ultimo.CanalId}> {Formatter.Timestamp(ultimo.Fecha)}:\n"
                    + CitaMensaje.Formatear(ultimo.Contenido, despedidaSettings.LargoMaximoCita);

            DiscordEmbedBuilder embedBuilder = new DiscordEmbedBuilder()
                .WithTitle("Tenemos una baja")
                .WithColor(DiscordColor.Red)
                .WithDescription(descripcion)
                .WithThumbnail(member.AvatarUrlPreferido())
                .WithImageUrl(imagenes.Despedida);

            await guild.Channels[config.Channels.General].SendMessageAsync(embedBuilder.Build());
        }
        catch (Exception ex) { await logService.LogException(guild, ex, $"Despedida de {member.Id}"); }
    }

    // Si la búsqueda falla, la despedida sale igual, sin la cita.
    private async Task<UltimoMensaje?> BuscarUltimoMensaje(DiscordGuild guild, DiscordMember member)
    {
        try
        {
            return await ultimoMensajeService.Buscar(guild, member.Id);
        }
        catch (Exception ex)
        {
            await logService.LogException(guild, ex, $"Buscar el último mensaje de {member.Id}");
            return null;
        }
    }
}
