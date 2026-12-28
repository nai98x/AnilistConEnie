using System.Globalization;
using AnilistConEnie.Application.Actividad;
using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Membership;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces.Repositories;
using AnilistConEnie.Domain.Entities;
using DSharpPlus;
using DSharpPlus.Entities;
using Microsoft.Extensions.Logging;

namespace AnilistConEnie.Bot.Helpers;

public class GuildMaintenanceService(ILogger<GuildMaintenanceService> logger, XpState xpState, InviteLinkState inviteLinkState, FechaEntradaState fechaEntradaState, BotConfiguration config, XpSettings xpSettings, LimpiezaMiembrosSettings limpiezaSettings, RangoRoles rangoRoles, RelojPais relojPais, DiscordLogService logService, DiscordBotService discordBotService, IUsuariosRepository usuariosRepository, IXpUsuariosRepository xpUsuariosRepository, IXpMultiplicadoresRepository xpMultiplicadoresRepository, IGrinchRepository grinchRepository, IXpDiarioRepository xpDiarioRepository, IChallengesRepository challengesRepository, IMensajesDiariosRepository mensajesDiariosRepository, INicknamesPermanentesRepository nicknamesPermanentesRepository, MensajesDiariosSettings mensajesDiariosSettings)
{
    private static readonly TimeSpan EsperaCargaMiembros = TimeSpan.FromSeconds(60);

    // Con más de 250 miembros Discord no manda los offline al conectar y DSharpPlus no los pide solo:
    // sin esto guild.Members solo tiene a quienes estaban conectados al arrancar.
    public async Task<bool> CargarMiembros(DiscordGuild guild)
    {
        try
        {
            using CancellationTokenSource limite = new(EsperaCargaMiembros);
            await foreach (DiscordMember _ in guild.EnumerateRequestMembersAsync(nonce: "startup", cancellationToken: limite.Token))
            {
            }

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo cargar la lista completa de miembros del servidor");
            await logService.GrabarLogGeneralError(guild, $"Carga de miembros en el arranque: {ex.Message}");
            return false;
        }
    }

    public async Task ClearInvitesRoleOnStartup(DiscordGuild guild)
    {
        try
        {
            DiscordRole inviteRole = guild.Roles[config.Roles.Invite];
            IEnumerable<KeyValuePair<ulong, DiscordMember>> usersWithInvitesRole = guild.Members.Where(x => x.Value.Roles.Any(y => y.Id == inviteRole.Id));
            foreach (KeyValuePair<ulong, DiscordMember> userPair in usersWithInvitesRole)
            {
                await userPair.Value.RevokeRoleAsync(inviteRole);
            }
        }
        catch (Exception ex) { await logService.LogException(guild, ex, "ClearInvitesRoleOnStartup"); }
    }

    public async Task ManageInvitesRole(DiscordGuild guild)
    {
        try
        {
            IReadOnlyDictionary<ulong, DateTime> linkRoleUsersCache = inviteLinkState.GetLinkRoleUsers();
            DiscordRole role = guild.Roles[config.Roles.Invite];

            IEnumerable<KeyValuePair<ulong, DiscordMember>> usersWithInvitesRole = guild.Members.Where(x => x.Value.Roles.Any(y => y.Id == role.Id));
            foreach (KeyValuePair<ulong, DiscordMember> userPair in usersWithInvitesRole)
            {
                if (linkRoleUsersCache.TryGetValue(userPair.Key, out DateTime expiration) && RelojServidor.Ahora > expiration)
                {
                    await userPair.Value.RevokeRoleAsync(role);
                    inviteLinkState.RemoveLinkRoleUser(userPair.Key);
                }
            }
        }
        catch (Exception ex) { await logService.LogException(guild, ex, "ManageInvitesRole"); }
    }

    public async Task ManagePermanentUsernames(DiscordGuild guild)
    {
        try
        {
            foreach (NicknamePermanente permanente in await nicknamesPermanentesRepository.GetLista())
            {
                try
                {
                    if (!guild.Members.TryGetValue((ulong)permanente.UserId, out DiscordMember? member))
                        continue;

                    // Mientras es el grinch manda el nickname del evento; al terminar el día se le devuelve este.
                    if (member.Roles.Any(x => x.Id == config.Roles.Grinch))
                        continue;

                    if (member.DisplayName != permanente.Nickname)
                        await member.ModifyAsync(x => x.Nickname = permanente.Nickname);
                }
                catch (Exception ex) { await logService.LogException(guild, ex, $"ManagePermanentUsernames ({permanente.UserId})"); }
            }
        }
        catch (Exception ex) { await logService.LogException(guild, ex, "ManagePermanentUsernames"); }
    }

    public async Task GrantXpPorMensaje(DiscordGuild guild, ulong userId)
    {
        if (!xpState.TryClaimXp(userId, TimeSpan.FromSeconds(xpSettings.CooldownSegundos)))
            return;

        try
        {
            if (!guild.Members.TryGetValue(userId, out DiscordMember? member) || member.IsBot)
                return;

            XpAccrual accrual = XpReward.Accrue(member.PremiumSince != null, Random.Shared, xpSettings.MinPorMensaje, xpSettings.MaxPorMensaje, xpSettings.MinBooster, xpSettings.MaxBooster);

            DiscordRole roleBefore = rangoRoles.GetRoleByXpActual(guild, member);
            bool alcanzaMultiplicador = XpMultiplicador.Corresponde(rangoRoles.RangoForRole(roleBefore.Id),
                fechaEntradaState.GetFechaEntrada(member.Id, member.JoinedAt), DateTimeOffset.UtcNow, xpSettings.MultiplicadorAntiguedadMinimaMeses);
            GrinchDiario? grinch = alcanzaMultiplicador ? await grinchRepository.Obtener(DateOnly.FromDateTime(RelojServidor.Hoy)) : null;
            decimal? multiplicadorGrinch = grinch is { Finalizado: false } && grinch.UserId == (long)userId ? grinch.Multiplicador : null;
            DateTime ahoraUtc = DateTime.UtcNow;
            List<MultiplicadorXp> multiplicadores = multiplicadorGrinch is null ? await xpMultiplicadoresRepository.ObtenerNoTerminados(ahoraUtc) : [];
            MultiplicadorXp? general = alcanzaMultiplicador ? XpMultiplicador.Vigente(multiplicadores, ahoraUtc) : null;
            MultiplicadorXp? promocion = XpMultiplicador.PromocionVigente(multiplicadores, userId, ahoraUtc);
            decimal multiplicador = XpMultiplicador.Efectivo(general, promocion, multiplicadorGrinch);
            int extraMultiplicador = XpMultiplicador.Extra(accrual.TotalGranted, multiplicador);
            long totalOtorgado = accrual.TotalGranted + extraMultiplicador;

            UserXp memberXp = await xpUsuariosRepository.AddRemove(userId, new UserXpDelta { Total = totalOtorgado, Booster = accrual.BoosterXp, Otros = extraMultiplicador });
            Telemetria.RegistrarXp(accrual.BaseXp, OrigenXp.Mensaje);
            Telemetria.RegistrarXp(accrual.BoosterXp, OrigenXp.Booster);
            Telemetria.RegistrarXp(extraMultiplicador, multiplicadorGrinch is null ? OrigenXp.Multiplicador : OrigenXp.Grinch);
            long xpAntes = memberXp.Total - totalOtorgado;
            DiscordRole roleAfter = rangoRoles.GetRoleByXp(guild, memberXp.Total);

            (bool habilitado, ulong usuarioId) debug = xpState.GetDebugXp();
            if (debug.habilitado && member.Id == debug.usuarioId)
            {
                bool subioRango = roleBefore.Id != roleAfter.Id;
                bool esBooster = member.PremiumSince != null;

                DiscordEmbedBuilder debugEmbed = new DiscordEmbedBuilder()
                    .WithAuthor(member.DisplayName, iconUrl: member.AvatarUrlPreferido())
                    .WithTitle("🐛 Debug XP · por mensaje")
                    .WithColor(subioRango ? DiscordColor.Gold : new DiscordColor("#5865F2"))
                    .AddField("XP ganada", $"**+{totalOtorgado}** XP", true)
                    .AddField("XP base", $"+{accrual.BaseXp}", true)
                    .AddField("XP booster", esBooster ? $"+{accrual.BoosterXp} 🚀" : "—", true)
                    .AddField("Multiplicador", extraMultiplicador == 0 ? "—" : $"x{multiplicador.ToString("0.##", CultureInfo.InvariantCulture)}{(multiplicadorGrinch is not null ? " 🎄 grinch" : promocion is not null ? " 🎁 promoción" : "")} → +{extraMultiplicador} (otros)", true)
                    .AddField("XP total", $"{xpAntes:N0} → **{memberXp.Total:N0}**", true)
                    .AddField("Booster acumulado", $"{memberXp.Booster:N0}", true)
                    .AddField("¿Boostea?", esBooster ? "Sí 💎" : "No", true)
                    .AddField("Rango", subioRango ? $"{roleBefore.Mention} → {roleAfter.Mention}  ⬆️" : roleAfter.Mention)
                    .WithTimestamp(DateTimeOffset.Now);

                DiscordChannel playroom = guild.Channels[config.Channels.Playroom];
                _ = playroom.SendMessageAsync(debugEmbed);
            }

            if (roleBefore != roleAfter || member.Roles.All(x => x.Id != roleAfter.Id))
            {
                await SubirRango(guild, member, roleBefore, roleAfter);
            }
        }
        catch (Exception ex)
        {
            await logService.LogException(guild, ex, $"XP por mensaje de {userId}");
        }
    }

    /// <summary>Deja el rol de rango del miembro acorde a su XP; si subió, lo anuncia en general.</summary>
    public async Task SincronizarRango(DiscordGuild guild, DiscordMember member, long xpTotal)
    {
        DiscordRole rangoActual = rangoRoles.GetRoleByXpActual(guild, member);
        DiscordRole rangoPorXp = rangoRoles.GetRoleByXp(guild, xpTotal);

        if (rangoActual.Id != rangoPorXp.Id)
            await SubirRango(guild, member, rangoActual, rangoPorXp);
    }

    private async Task SubirRango(DiscordGuild guild, DiscordMember member, DiscordRole oldRango, DiscordRole newRango)
    {
        DiscordChannel channel = guild.Channels[config.Channels.General];
        DiscordEmoji emote = await DiscordEmojiHelper.GetApplicationEmojiAsync(discordBotService.Client, config.Emotes.Bot.UmaPoints);
        bool yaTieneNuevoRango = false;

        try
        {
            yaTieneNuevoRango = member.Roles.Any(x => x.Id == newRango.Id);

            await rangoRoles.AplicarRangoAsync(member, oldRango, newRango);

            if (!yaTieneNuevoRango && RangoJerarquia.EsAscenso(rangoRoles.RangoForRole(oldRango.Id), rangoRoles.RangoForRole(newRango.Id)))
                await logService.GrabarLogSubidaRango(guild, member, oldRango, newRango);
        }
        catch (Exception ex)
        {
            await logService.LogException(guild, ex, $"Cambio de rango de {member.Id} a {newRango.Name}");
        }

        if (RangoJerarquia.EsDescenso(rangoRoles.RangoForRole(oldRango.Id), rangoRoles.RangoForRole(newRango.Id)))
            return;

        if (!yaTieneNuevoRango)
        {
            string descripcion = $"Tu spam en el server dio frutos y subiste al rango {newRango.Mention} {emote}";

            string? beneficios = RangoBeneficios.Items(rangoRoles.RangoForRole(newRango.Id), guild, config);
            if (beneficios != null)
                descripcion += $"\n\n**Beneficios desbloqueados:**\n{beneficios}";

            DiscordMessageBuilder builder = new();

            builder.WithContent(member.Mention);
            builder.AddEmbed(new DiscordEmbedBuilder()
                .WithTitle($"¡Felicitaciones {member.DisplayName}!")
                .WithDescription(descripcion)
                .WithImageUrl("https://media.discordapp.net/attachments/862410361595625522/864343455798919188/Omake_Gif_Anime.gif?ex=66d7d012&is=66d67e92&hm=02039c7a1566df59f6486bd013e38b8f1205e21b9c9b474f24727aad96a68d53&=")
                .WithThumbnail("https://media.discordapp.net/attachments/879612956848062514/879628082921762826/imagen_2021-07-15_150953_1.png"));
            builder.AddMention(new UserMention(member.Id));

            await channel.SendMessageAsync(builder);
        }
        else
        {
            await logService.GrabarLogGeneralError(guild, $"El usuario {member.Mention} ya tenia el rango {newRango.Mention}\nSe omite mensaje de subir rango en general");
        }
    }

    public async Task ManageBirthdayRole(DiscordGuild guild)
    {
        try
        {
            DiscordChannel canal = guild.Channels[config.Channels.General];
            DiscordRole role = guild.Roles[config.Roles.Cumple];

            List<Usuario> cumples = await usuariosRepository.GetCumples();

            HashSet<ulong> cumpleaneros = [];
            foreach (Usuario usuario in cumples)
            {
                try
                {
                    if (!guild.Members.TryGetValue((ulong)usuario.UserId, out DiscordMember? userBday)) continue;
                    if (!CumpleCalculator.EsDelDia(usuario, await relojPais.HoyDe(guild, userBday))) continue;

                    cumpleaneros.Add(userBday.Id);

                    if (userBday.Roles.All(x => x.Id != role.Id) && rangoRoles.RangoAPartirDe(guild, userBday, RangoEnum.Casual, true))
                    {
                        await userBday.GrantRoleAsync(role);

                        await canal.SendMessageAsync(
                            new DiscordEmbedBuilder()
                                .WithTitle($"¡Feliz cumpleaños {userBday.DisplayName}!")
                                .WithDescription($"Todos mandenle saluditos a {userBday.Mention}")
                                .WithImageUrl("https://media.discordapp.net/attachments/867856756901937202/1055623590235607070/3434c4b692a5176c13079980e94dd6df.gif")
                                .WithColor(DiscordColor.Blurple)
                                .WithThumbnail(userBday.AvatarUrlPreferido())
                        );
                    }
                }
                catch (Exception ex) { await logService.LogException(guild, ex, "ManageBirthdayRole (grant cumpleaños)"); }
            }

            IEnumerable<KeyValuePair<ulong, DiscordMember>> usersWithBirthdayRole = guild.Members.Where(x => x.Value.Roles.Any(y => y.Id == role.Id));
            foreach (KeyValuePair<ulong, DiscordMember> userPair in usersWithBirthdayRole)
            {
                if (cumpleaneros.Contains(userPair.Key)) continue;

                try
                {
                    await userPair.Value.RevokeRoleAsync(role);
                }
                catch (Exception ex) { await logService.LogException(guild, ex, $"ManageBirthdayRole (revocar a {userPair.Key})"); }
            }
        }
        catch (Exception ex) { await logService.LogException(guild, ex, "ManageBirthdayRole"); }
    }

    public async Task ManageAniversaries(DiscordGuild guild)
    {
        try
        {
            DateTime now = RelojServidor.Ahora;
            int guildCreationYear = guild.CreationTimestamp.Year;

            List<KeyValuePair<ulong, DiscordMember>> membersAniversaries = guild.Members
                .Where(x => AniversarioCalculator.EsAniversarioAhora(fechaEntradaState.GetFechaEntrada(x.Key, x.Value.JoinedAt), now, guildCreationYear))
                .OrderBy(x => fechaEntradaState.GetFechaEntrada(x.Key, x.Value.JoinedAt))
                .ToList();

            DiscordChannel canal = guild.Channels[config.Channels.General];

            foreach (KeyValuePair<ulong, DiscordMember> memberPair in membersAniversaries)
            {
                try
                {
                    DiscordMember member = memberPair.Value;

                    if (!rangoRoles.RangoAPartirDe(guild, member, RangoEnum.Kouhai, true))
                        continue;

                    DateTimeOffset joinedAt = fechaEntradaState.GetFechaEntrada(member.Id, member.JoinedAt);
                    int yearsInServer = AniversarioCalculator.AniosEnServidor(joinedAt, now);

                    await canal.SendMessageAsync(new DiscordEmbedBuilder()
                        .WithTitle("¡Aniversario en el servidor!")
                        .WithDescription($"{member.Mention} cumple **{yearsInServer} año(s)** en el servidor hoy.\n\nEntró el {Formatter.Timestamp(joinedAt, TimestampFormat.LongDateTime)}")
                        .WithColor(DiscordColor.Gold)
                        .WithThumbnail(member.AvatarUrlPreferido())
                        .WithImageUrl("https://i.pinimg.com/originals/58/ee/7c/58ee7cf98c50002d1af055a407ae4d62.gif"));
                }
                catch (Exception ex)
                {
                    await logService.LogException(guild, ex, $"Aniversario de {memberPair.Key}");
                }
            }
        }
        catch (Exception ex)
        {
            await logService.LogException(guild, ex, "ManageAniversaries");
        }
    }

    public async Task ManageNewUsuarios(DiscordGuild guild)
    {
        DiscordRole noVerificadoRole = guild.Roles[config.Roles.NoVinculado];
        DiscordRole miembroRole = guild.Roles[config.Roles.Miembro];

        List<DiscordMember> newMembers = guild.Members.Values.Where(x => !x.IsBot && !x.Roles.Contains(miembroRole) && !x.Roles.Contains(noVerificadoRole)).ToList();
        foreach (DiscordMember member in newMembers)
        {
            try
            {
                await member.GrantRoleAsync(noVerificadoRole);
            }
            catch (Exception ex) { await logService.LogException(guild, ex, $"ManageNewUsuarios ({member.Id})"); }
        }
    }
    
    public async Task ManageFechasEntrada(DiscordGuild guild)
    {
        try
        {
            Dictionary<ulong, DateTime> joinedAts = guild.Members.Values.Where(x => !x.IsBot).ToDictionary(x => x.Id, x => x.JoinedAt.UtcDateTime);
            int completadas = await usuariosRepository.CompletarFechasEntrada(joinedAts);
            if (completadas > 0)
                logger.LogInformation("Fechas de entrada completadas con el joined_at de Discord: {Cantidad}", completadas);
        }
        catch (Exception ex) { await logService.LogException(guild, ex, "ManageFechasEntrada"); }

        fechaEntradaState.FillFechasEntrada(await usuariosRepository.GetFechasEntrada());
    }

    public async Task ManageUsuariosAusentes(DiscordGuild guild)
    {
        // Bajas que no pasaron por GuildMemberRemoved (se fueron con el bot apagado).
        if (discordBotService.Debug) return;

        List<UsuarioAnilist> ausentes = (await usuariosRepository.GetVinculados())
            .Where(x => !guild.Members.ContainsKey((ulong)x.UserId))
            .ToList();

        foreach (UsuarioAnilist usuario in ausentes)
        {
            try
            {
                await logService.BorrarMensajeUsuarioAnilist(guild, usuario.MessageId);
                await usuariosRepository.Desvincular((ulong)usuario.UserId);
                logger.LogInformation("Usuario ausente {UserId} desvinculado ({AnilistUrl})", usuario.UserId, usuario.AnilistURL);
            }
            catch (Exception ex) { await logService.LogException(guild, ex, $"ManageUsuariosAusentes ({usuario.UserId})"); }
        }
    }

    public async Task ManageUsuariosActivos(DiscordGuild guild)
    {
        DiscordRole inactivoRole = guild.Roles.First(x => x.Key == config.Roles.Inactivo).Value;
        DateTimeOffset ahora = DateTimeOffset.UtcNow;

        List<UsuarioActivo> usuariosActivos = await usuariosRepository.GetUsuariosActivos(guild.Members.Keys.ToHashSet(), limpiezaSettings.RolInactivoMeses);
        HashSet<long> activosIds = usuariosActivos.Select(x => x.UserId).ToHashSet();

        foreach (KeyValuePair<ulong, DiscordMember> user in guild.Members.Where(x => !x.Value.IsBot))
        {
            try
            {
                DateTimeOffset fechaEntrada = fechaEntradaState.GetFechaEntrada(user.Key, user.Value.JoinedAt);
                bool corresponde = InactividadCalculator.CorrespondeRolInactivo(fechaEntrada, activosIds.Contains((long)user.Key), ahora, limpiezaSettings.RolInactivoMeses);
                bool loTiene = user.Value.Roles.Any(x => x.Id == inactivoRole.Id);

                if (corresponde && !loTiene)
                    await user.Value.GrantRoleAsync(inactivoRole);
                else if (!corresponde && loTiene)
                    await user.Value.RevokeRoleAsync(inactivoRole);
            }
            catch (Exception ex) { await logService.LogException(guild, ex, $"ManageUsuariosActivos ({user.Key})"); }
        }
    }
    
    public async Task ManageRolActivoEnComunidad(DiscordGuild guild)
    {
        // En debug el conteo no se registra: sincronizar contra esa base le sacaría el rol a todos.
        if (discordBotService.Debug) return;

        DiscordRole activoRole = guild.Roles[config.Roles.ActivoEnComunidad];
        (DateOnly desde, DateOnly hasta) = RolActivoComunidad.Ventana(DateOnly.FromDateTime(RelojServidor.Hoy), mensajesDiariosSettings.RolActivoVentanaDias);

        Dictionary<long, UsuarioMensajes> totales = (await mensajesDiariosRepository.ObtenerTotales(desde, hasta, config.Channels.General)).ToDictionary(x => x.UserId);
        DateTimeOffset ahora = DateTimeOffset.UtcNow;

        foreach (DiscordMember member in guild.Members.Values.Where(x => !x.IsBot))
        {
            try
            {
                bool corresponde = totales.TryGetValue((long)member.Id, out UsuarioMensajes? total)
                    && RolActivoComunidad.Corresponde(total.Total, total.MaximoEnUnCanal, total.Dias, mensajesDiariosSettings.RolActivoMasDeMensajes,
                        mensajesDiariosSettings.RolActivoMinimoFueraDelCanalPrincipal, mensajesDiariosSettings.RolActivoMinimoDias,
                        fechaEntradaState.GetFechaEntrada(member.Id, member.JoinedAt), ahora, mensajesDiariosSettings.RolActivoAntiguedadMinimaMeses);
                bool loTiene = member.Roles.Any(x => x.Id == activoRole.Id);

                if (corresponde && !loTiene)
                    await member.GrantRoleAsync(activoRole);
                else if (!corresponde && loTiene)
                    await member.RevokeRoleAsync(activoRole);
            }
            catch (Exception ex) { await logService.LogException(guild, ex, "Rol activo en comunidad"); }
        }
    }

    public async Task ManageColoresRango(DiscordGuild guild)
    {
        // En debug la XP no se acumula: comparar contra esa base le quitaría colores merecidos.
        if (discordBotService.Debug) return;

        Dictionary<ulong, RangoEnum> rangoPorColor = config.Roles.ColoresRango.ToDictionary(c => c.RoleId, c => Enum.Parse<RangoEnum>(c.Rango));
        Dictionary<ulong, UserXp> xpPorUsuario = await xpUsuariosRepository.ObtenerXpPorUsuario();

        foreach (DiscordMember member in guild.Members.Values.Where(x => !x.IsBot).ToList())
        {
            long xp = xpPorUsuario.TryGetValue(member.Id, out UserXp? memberXp) ? memberXp.Total : 0;
            HashSet<ulong> noMerecidos = [.. ColoresRango.NoMerecidos(member.Roles.Select(x => x.Id), rangoPorColor, xp)];

            foreach (DiscordRole color in member.Roles.Where(x => noMerecidos.Contains(x.Id)).ToList())
            {
                try
                {
                    await member.RevokeRoleAsync(color, "Color no desbloqueado por su rango de XP");
                    logger.LogInformation("Color {Color} quitado a {UserId} (XP {Xp})", color.Name, member.Id, xp);
                }
                catch (Exception ex) { await logService.LogException(guild, ex, $"ManageColoresRango ({member.Id})"); }
            }
        }
    }

    public async Task ManageChallenges(DiscordGuild guild)
    {
        if (discordBotService.Debug) return;

        List<Challenge> challenges = await challengesRepository.GetLista();
        DateTime hoy = RelojServidor.Hoy;
        List<Challenge> cerrados = [];

        foreach (Challenge challenge in challenges.Where(x => ChallengePolicy.EstaVencido(x, hoy)))
        {
            await challengesRepository.Cerrar(challenge.Id);
            cerrados.Add(challenge);
        }

        if (cerrados.Count == 0) return;

        string lista = string.Join('\n', cerrados.Select(c =>
            $"- [{c.Nombre}]({c.Link}) (vencimiento: {c.Vencimiento!.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)})"));

        await guild.Channels[config.Channels.Moderacion].SendMessageAsync(new DiscordEmbedBuilder()
            .WithTitle(cerrados.Count == 1 ? "Challenge cerrado automáticamente" : "Challenges cerrados automáticamente")
            .WithDescription($"{lista}\n\nSi alguno debe seguir abierto, se puede extender con `/challenges set` (modo Editar): " +
                             "elegir el challenge, tocar **Reabrir (nueva fecha)** y guardar.")
            .WithColor(DiscordColor.Orange));
    }

    public async Task ManageXpUserHistory(DiscordGuild guild)
    {
        List<UserXp> rankings = await xpUsuariosRepository.ObtenerRankingDelGuild(guild);
        await xpDiarioRepository.Snapshot(DateOnly.FromDateTime(RelojServidor.Hoy), rankings);
    }

    /// <summary>Toma el snapshot de hoy si la tarea diaria no llegó a hacerlo (bot apagado a medianoche).</summary>
    public async Task RecuperarXpUserHistory(DiscordGuild guild)
    {
        if (discordBotService.Debug) return;

        DateOnly hoy = DateOnly.FromDateTime(RelojServidor.Hoy);
        // Volver a tomarlo a mitad del día le sumaría al inicio la XP ya ganada hoy.
        if (await xpDiarioRepository.ExisteDia(hoy)) return;

        await ManageXpUserHistory(guild);
        logger.LogWarning("Faltaba el historial de XP del {Fecha}: se tomó en el arranque", hoy);
    }
    
    public async Task ManageUnlinkedAccounts(DiscordClient client)
    {
        DiscordGuild guild = client.Guilds[config.GuildId];
        DiscordRole noVerificadoRole = guild.Roles[config.Roles.NoVinculado];
        DiscordRole miembroRole = guild.Roles[config.Roles.Miembro];
        List<KeyValuePair<ulong, DiscordMember>> miembrosNoVerificados = guild.Members.Where(x => x.Value.Roles.Contains(noVerificadoRole)).ToList();

        foreach (KeyValuePair<ulong, DiscordMember> member in miembrosNoVerificados)
        {
            try
            {
                if (member.Value.JoinedAt.AddDays(limpiezaSettings.GraciaNoVinculadoDias) >= DateTimeOffset.UtcNow) continue;
                
                DiscordMember memberNew = await guild.GetMemberAsync(member.Key, true);
                if (memberNew.Roles.Contains(noVerificadoRole) && !memberNew.Roles.Contains(miembroRole))
                    await member.Value.RemoveAsync($"Kick automatico - {limpiezaSettings.GraciaNoVinculadoDias} días sin vincular");
            }
            catch (Exception ex) { await logService.LogException(guild, ex, "ManageUnlinkedAccounts"); }
        }
    }
    
    public async Task ManageFundadores(DiscordGuild guild)
    {
        try
        {
            DateTimeOffset guildCreation = guild.CreationTimestamp;
            DiscordRole fundadorRole = guild.Roles[config.Roles.Fundador];
            DiscordRole noVerificadoRole = guild.Roles[config.Roles.NoVinculado];

            foreach (DiscordMember member in guild.Members.Values.ToList())
            {
                bool correspondeRol = FundadorCalculator.EsFundador(fechaEntradaState.GetFechaEntrada(member.Id, member.JoinedAt), guildCreation) && !member.Roles.Contains(noVerificadoRole) && !member.IsBot;
                bool tieneRol = member.Roles.Contains(fundadorRole);

                try
                {
                    if (correspondeRol && !tieneRol)
                        await member.GrantRoleAsync(fundadorRole);
                    else if (!correspondeRol && tieneRol)
                        await member.RevokeRoleAsync(fundadorRole);
                }
                catch (Exception ex) { await logService.LogException(guild, ex, "ManageFundadores"); }
            }
        }
        catch (Exception ex) { await logService.LogException(guild, ex, "ManageFundadores"); }
    }
}