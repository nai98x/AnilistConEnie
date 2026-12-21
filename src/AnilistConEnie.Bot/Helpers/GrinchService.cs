using AnilistConEnie.Application.Grinch;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

public class GrinchService(BotConfiguration config, GrinchSettings grinchSettings, XpSettings xpSettings, RangoRoles rangoRoles, FechaEntradaState fechaEntradaState, DiscordLogService logService, IGrinchRepository grinchRepository, IMensajesDiariosRepository mensajesDiariosRepository)
{
    private DateOnly? _diaSinCandidatos;

    /// <summary>
    /// Deja el estado de Discord acorde a la base: termina a los grinches de días anteriores, elige (y anuncia)
    /// el del día si corresponde y no se eligió, y le sostiene el nickname y el rol mientras dure su día.
    /// </summary>
    public async Task ManageGrinch(DiscordGuild guild)
    {
        try
        {
            await Sincronizar(guild);
        }
        catch (Exception ex) { await logService.LogException(guild, ex, "ManageGrinch"); }
    }

    private async Task Sincronizar(DiscordGuild guild)
    {
        DateOnly hoy = DateOnly.FromDateTime(RelojServidor.Hoy);

        // Va antes de elegir: si el de ayer vuelve a salir (en otro evento), se guarda su nickname real.
        foreach (GrinchDiario pendiente in await grinchRepository.ObtenerPendientes(hoy))
            await Finalizar(guild, pendiente);

        GrinchDiario? grinch = await grinchRepository.Obtener(hoy);
        bool nuevo = false;
        if (grinch is null)
        {
            grinch = await Elegir(guild, hoy);
            nuevo = grinch is not null;
        }

        ulong? grinchActual = grinch is { Finalizado: false } ? (ulong)grinch.UserId : null;
        await QuitarRolASobrantes(guild, grinchActual);

        if (grinchActual is not null && guild.Members.TryGetValue(grinchActual.Value, out DiscordMember? member))
        {
            await Aplicar(guild, member);
            if (nuevo)
                await Anunciar(guild, member);
        }
    }

    /// <summary>Termina en el momento a los grinches de un evento que todavía no terminaron (antes de borrarlo).</summary>
    public async Task FinalizarEvento(DiscordGuild guild, long eventoId)
    {
        foreach (GrinchDiario grinch in (await grinchRepository.ObtenerDelEvento(eventoId)).Where(x => !x.Finalizado))
            await Finalizar(guild, grinch);
    }

    private async Task<GrinchDiario?> Elegir(DiscordGuild guild, DateOnly hoy)
    {
        GrinchEvento? evento = GrinchPolicy.EventoDelDia(await grinchRepository.ObtenerEventosNoTerminados(hoy), hoy);
        if (evento is null || _diaSinCandidatos == hoy)
            return null;

        DateOnly ayer = hoy.AddDays(-1);
        IEnumerable<UsuarioMensajes> totales = (await mensajesDiariosRepository.ObtenerTotales(ayer, ayer, config.Channels.General))
            .Where(x => guild.Members.TryGetValue((ulong)x.UserId, out DiscordMember? m) && PuedeSerGrinch(guild, m));
        HashSet<long> yaFueron = (await grinchRepository.ObtenerDelEvento(evento.Id)).Select(x => x.UserId).ToHashSet();

        long? elegido = GrinchPolicy.Elegir(GrinchPolicy.Pool(totales, yaFueron, grinchSettings.TamanoPool), Random.Shared);
        if (elegido is null)
        {
            _diaSinCandidatos = hoy;
            await logService.GrabarLogGeneralWarning(guild, $"No hay candidatos para el grinch del {hoy:dd/MM/yyyy}: ayer no escribió nadie de rango {XpMultiplicador.RangoMinimo} o superior y al menos {xpSettings.MultiplicadorAntiguedadMinimaMeses} mes(es) en el servidor que no haya sido grinch en el evento #{evento.Id}.");
            return null;
        }

        DiscordMember member = guild.Members[(ulong)elegido.Value];
        if (!await grinchRepository.Crear(hoy, evento.Id, member.Id, member.Nickname))
            return await grinchRepository.Obtener(hoy);

        return new GrinchDiario
        {
            Fecha = hoy,
            EventoId = evento.Id,
            UserId = (long)member.Id,
            NicknameAnterior = member.Nickname,
            Multiplicador = evento.Multiplicador
        };
    }

    // El bot no puede cambiarle el nickname ni los roles a quien está a su altura o por encima (ni al dueño).
    private bool PuedeSerGrinch(DiscordGuild guild, DiscordMember member) =>
        !member.IsBot && member.Hierarchy < guild.CurrentMember.Hierarchy &&
        XpMultiplicador.Corresponde(rangoRoles.RangoForRole(rangoRoles.GetRoleByXpActual(guild, member).Id),
            fechaEntradaState.GetFechaEntrada(member.Id, member.JoinedAt), DateTimeOffset.UtcNow, xpSettings.MultiplicadorAntiguedadMinimaMeses);

    private async Task Aplicar(DiscordGuild guild, DiscordMember member)
    {
        try
        {
            if (member.Roles.All(x => x.Id != config.Roles.Grinch))
                await member.GrantRoleAsync(guild.Roles[config.Roles.Grinch]);

            if (member.Nickname != GrinchPolicy.Nickname)
                await member.ModifyAsync(x => x.Nickname = GrinchPolicy.Nickname);
        }
        catch (Exception ex) { await logService.LogException(guild, ex, $"Aplicar grinch a {member.Id}"); }
    }

    private async Task Finalizar(DiscordGuild guild, GrinchDiario grinch)
    {
        if (guild.Members.TryGetValue((ulong)grinch.UserId, out DiscordMember? member))
        {
            try
            {
                if (member.Roles.Any(x => x.Id == config.Roles.Grinch))
                    await member.RevokeRoleAsync(guild.Roles[config.Roles.Grinch]);

                if (member.Nickname != grinch.NicknameAnterior)
                    await member.ModifyAsync(x => x.Nickname = grinch.NicknameAnterior ?? string.Empty);
            }
            catch (Exception ex) { await logService.LogException(guild, ex, $"Fin del grinch de {grinch.UserId}"); }
        }

        await grinchRepository.Finalizar(grinch.Fecha);
    }

    private async Task QuitarRolASobrantes(DiscordGuild guild, ulong? grinchActual)
    {
        foreach (DiscordMember member in guild.Members.Values.Where(x => x.Id != grinchActual && x.Roles.Any(y => y.Id == config.Roles.Grinch)).ToList())
        {
            try
            {
                await member.RevokeRoleAsync(guild.Roles[config.Roles.Grinch]);
            }
            catch (Exception ex) { await logService.LogException(guild, ex, $"Quitar rol grinch a {member.Id}"); }
        }
    }

    public DiscordEmbedBuilder Anuncio(DiscordMember member)
    {
        DiscordEmbedBuilder embed = new DiscordEmbedBuilder()
            .WithTitle("NUEVO GRINCH")
            .WithDescription($"El grinch del día de hoy es **{member.GlobalName ?? member.Username}** ({member.Mention})")
            .WithThumbnail(member.AvatarUrlPreferido())
            .WithFooter("Robarás y ganarás más experiencia que los demás... ¿pero a qué precio?")
            .WithColor(DiscordColor.Green);

        if (!string.IsNullOrWhiteSpace(grinchSettings.ImagenUrl))
            embed.WithImageUrl(grinchSettings.ImagenUrl);

        return embed;
    }

    private async Task Anunciar(DiscordGuild guild, DiscordMember member)
    {
        try
        {
            await guild.Channels[config.Channels.General].SendMessageAsync(Anuncio(member));
        }
        catch (Exception ex) { await logService.LogException(guild, ex, $"Anuncio del grinch {member.Id}"); }
    }
}
