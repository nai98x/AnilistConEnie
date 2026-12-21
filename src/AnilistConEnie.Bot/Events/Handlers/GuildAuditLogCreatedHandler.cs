using AnilistConEnie.Application.Moderation;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.Entities.AuditLogs;
using DSharpPlus.EventArgs;

namespace AnilistConEnie.Bot.Events.Handlers;

public class GuildAuditLogCreatedHandler(DiscordBotService discordBotService, BotConfiguration config, DiscordLogService logService)
{
    public async Task Handle(DiscordClient client, GuildAuditLogCreatedEventArgs args)
    {
        if (args.Guild.Id != config.GuildId || discordBotService.Debug) return;

        // DSharpPlus entrega la entrada en null cuando no conoce el tipo de acción.
        DiscordAuditLogEntry? entrada = args.AuditLogEntry;
        if (entrada?.UserResponsible is null) return;

        (ulong objetivoId, List<AccionModeracion> acciones) = entrada switch
        {
            DiscordAuditLogKickEntry kick => (kick.Target.Id, [new AccionModeracion("Un miembro fue expulsado", DiscordColor.Orange, true)]),
            DiscordAuditLogBanEntry { ActionType: DiscordAuditLogActionType.Unban } unban => (unban.Target.Id, [new AccionModeracion("Se quitó el ban a un usuario", DiscordColor.Green, true)]),
            DiscordAuditLogBanEntry ban => (ban.Target.Id, [new AccionModeracion("Un miembro fue baneado", DiscordColor.DarkRed, true)]),
            DiscordAuditLogMemberUpdateEntry cambio => (cambio.Target.Id, AccionesDeCambio(cambio)),
            _ => (0UL, new List<AccionModeracion>())
        };
        if (acciones.Count == 0) return;

        try
        {
            DiscordUser responsable = await ResolverUsuario(client, args.Guild, entrada.UserResponsible.Id);
            acciones.RemoveAll(x => !RegistroModeracion.Corresponde(x.EsSancion, responsable.Id, responsable.IsBot, objetivoId));
            if (acciones.Count == 0) return;

            DiscordUser objetivo = await ResolverUsuario(client, args.Guild, objetivoId);
            foreach (AccionModeracion accion in acciones)
                await logService.GrabarLogModeracion(args.Guild, objetivo, responsable, accion, entrada.Reason);
        }
        catch (Exception ex) { await logService.LogException(args.Guild, ex, $"Log de moderación ({entrada.ActionType})", notFoundEsBenigno: false); }
    }

    private static List<AccionModeracion> AccionesDeCambio(DiscordAuditLogMemberUpdateEntry cambio)
    {
        List<AccionModeracion> acciones = [];

        if (cambio.TimeoutChange.After is { } hasta)
            acciones.Add(new AccionModeracion("Un miembro recibió un timeout", DiscordColor.Orange, true,
                $"Hasta: {Formatter.Timestamp(new DateTimeOffset(hasta), TimestampFormat.LongDateTime)} ({Formatter.Timestamp(new DateTimeOffset(hasta))})"));
        else if (cambio.TimeoutChange.Before is not null)
            acciones.Add(new AccionModeracion("Se quitó el timeout a un miembro", DiscordColor.Green, true));

        if (cambio.NicknameChange.Before != cambio.NicknameChange.After)
            acciones.Add(new AccionModeracion("Se cambió el apodo de un miembro", DiscordColor.Yellow, false,
                $"Antes: {Apodo(cambio.NicknameChange.Before)}",
                $"Después: {Apodo(cambio.NicknameChange.After)}"));

        List<string> roles = [.. DetalleRoles("Agregados", cambio.AddedRoles), .. DetalleRoles("Quitados", cambio.RemovedRoles)];
        if (roles.Count > 0)
            acciones.Add(new AccionModeracion("Se cambiaron los roles de un miembro", DiscordColor.Yellow, false, [.. roles]));

        if (cambio.MuteChange.Before != cambio.MuteChange.After)
            acciones.Add(new AccionModeracion(
                cambio.MuteChange.After == true ? "Un miembro fue silenciado en voz" : "Se quitó el silencio en voz a un miembro",
                DiscordColor.Yellow, false));

        if (cambio.DeafenChange.Before != cambio.DeafenChange.After)
            acciones.Add(new AccionModeracion(
                cambio.DeafenChange.After == true ? "Un miembro fue ensordecido en voz" : "Se quitó el ensordecimiento en voz a un miembro",
                DiscordColor.Yellow, false));

        return acciones;
    }

    private static string Apodo(string? apodo) => string.IsNullOrEmpty(apodo) ? "sin apodo" : Formatter.InlineCode(apodo);

    private static IEnumerable<string> DetalleRoles(string etiqueta, IReadOnlyList<DiscordRole?>? roles)
    {
        List<string> menciones = [.. (roles ?? []).OfType<DiscordRole>().Select(x => x.Mention)];
        return menciones.Count > 0 ? [$"{etiqueta}: {string.Join(" ", menciones)}"] : [];
    }

    // La entrada trae al usuario vacío (solo el id) cuando ya no está en la caché del servidor.
    private static async Task<DiscordUser> ResolverUsuario(DiscordClient client, DiscordGuild guild, ulong id) =>
        guild.Members.TryGetValue(id, out DiscordMember? member) ? member : await client.GetUserAsync(id);
}
