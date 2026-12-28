using AnilistConEnie.Application.Anilist;
using AnilistConEnie.Application.Membership;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities.Anilist;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using AnilistConEnie.Domain.Entities;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.Exceptions;

namespace AnilistConEnie.Bot.Helpers;

public class AnilistService(ChallengePostsState challengePostsState, FechaEntradaState fechaEntradaState, BotConfiguration config, LimpiezaMiembrosSettings limpiezaSettings, RangoRoles rangoRoles, DiscordLogService logService, AnilistServerScoreService scoreService, IYumikoRepository yumikoRepository, IUsuariosRepository usuariosRepository, IAnilistBaneadosRepository anilistBaneadosRepository, IAnilistApprovalRepository anilistApprovalRepository, IAnilistClient anilistClient, IXpUsuariosRepository xpUsuariosRepository)
{
    public async Task TerminarVinculacion(DiscordClient client, DiscordUser user, DiscordMember member, DiscordGuild guild, AnilistUser anilistUser, bool aprobadaManualmente)
    {
        DiscordEmbedBuilder bienvenidaEmbed = new()
        {
            Title = $"¡Bienvenido {member.DisplayName}!",
            Description = $"Hola {member.Mention}, ¡Bienvenido a **Añilist**! Eres nuestro **miembro nº {guild.MemberCount}**\n\n" +
                          $"Puedes revocar el acceso del bot desde AniList en {Formatter.MaskedUrl("Settings → Apps", new Uri(VinculacionAnilistWeb.UrlAppsAnilist))}.",
            ImageUrl = $"https://images-ext-2.discordapp.net/external/S1VMfYfgS0oqoMukCNxKw5HsZxZQTEvWkpG-4Q3qVyA/https/cdn-longterm.mee6.xyz/plugins/welcome/images/{config.GuildId}/20b91584d1b680f1905f5b2f5295a44907bd17e876c56ab10de43f1cd406d1db.gif",
            Color = DiscordEmojiHelper.GetColor()
        };

        DiscordEmbedBuilder newProfileEmbed = new()
        {
            Color = DiscordColor.Green,
            Title = "Nuevo perfil vinculado",
            Description = $"AniList de {user.Mention}",
            Thumbnail = new DiscordEmbedBuilder.EmbedThumbnail
            {
                Url = anilistUser.AvatarMedium ?? string.Empty
            },
            Author = new DiscordEmbedBuilder.EmbedAuthor
            {
                Url = anilistUser.SiteUrl,
                Name = anilistUser.Name,
                IconUrl = member.AvatarUrlPreferido()
            }
        };

        if (!string.IsNullOrEmpty(anilistUser.BannerImage))
        {
            newProfileEmbed.WithImageUrl(anilistUser.BannerImage);
        }

        DiscordLinkButtonComponent profile = new($"{anilistUser.SiteUrl}", "Perfil", false, new DiscordComponentEmoji("👤"));
        DiscordLinkButtonComponent animeList = new($"{anilistUser.SiteUrl}/animelist", "Lista de anime", false, new DiscordComponentEmoji("📺"));
        DiscordLinkButtonComponent mangaList = new($"{anilistUser.SiteUrl}/mangalist", "Lista de manga", false, new DiscordComponentEmoji("📖"));

        DiscordChannel perfiles = guild.Channels[config.Channels.Perfiles];
        DiscordMessage? mensaje = null;
        UsuarioAnilist? usrPreexistente = await usuariosRepository.GetPerfil(member.Id);
        
        try
        {
            if (usrPreexistente is not null)
            {
                mensaje = await perfiles.GetMessageAsync((ulong)usrPreexistente.MessageId);
                await mensaje.ModifyAsync($"**Perfil de {member.Mention}**\n\n{anilistUser.SiteUrl}");
            }
        }
        catch (NotFoundException ex) { await logService.LogException(guild, ex, "TerminarVinculacion - perfil preexistente"); }

        mensaje ??= await perfiles.SendMessageAsync($"**Perfil de {member.Mention}**\n\n{anilistUser.SiteUrl}");

        await usuariosRepository.Upsert(member.Id, anilistUser.SiteUrl, (long)mensaje.Id, member.JoinedAt.UtcDateTime);
        fechaEntradaState.RegistrarSiNoExiste(member.Id, member.JoinedAt);
        try
        {
            await yumikoRepository.VincularAnilist(member.Id, anilistUser.Id);
        }
        catch (Exception ex) { await logService.LogException(guild, ex, "TerminarVinculacion - espejo del vínculo en Yumiko"); }

        UserXp prevXp = await xpUsuariosRepository.Obtener(user.Id) ?? new UserXp();

        DiscordMessageBuilder msgBuilder = new DiscordMessageBuilder()
            .WithContent(user.Mention)
            .AddEmbed(bienvenidaEmbed.Build())
            .AddEmbed(newProfileEmbed.Build())
            .AddActionRowComponent(profile, animeList, mangaList)
            .WithAllowedMention(new UserMention(user.Id));

        await guild.Channels[config.Channels.General].SendMessageAsync(msgBuilder);

        try
        {
            DiscordRole miembroRole = guild.Roles[config.Roles.Miembro];
            DiscordRole desvinculadoRole = guild.Roles[config.Roles.NoVinculado];
            await member.GrantRoleAsync(miembroRole);
            await member.RevokeRoleAsync(desvinculadoRole);

            if (FundadorCalculator.EsFundador(fechaEntradaState.GetFechaEntrada(member.Id, member.JoinedAt), guild.CreationTimestamp))
                await member.GrantRoleAsync(guild.Roles[config.Roles.Fundador]);

            if (prevXp.Total > 0)
            {
                DiscordRole role = rangoRoles.GetRoleByXp(guild, prevXp.Total);
                if (!member.Roles.Any(x => x.Id == role.Id))
                {
                    await member.GrantRoleAsync(role);
                }
            }
        }
        catch (Exception ex)
        {
            await logService.LogException(guild, ex, $"Vinculación de AniList - rol miembro de {user.Id}");
        }

        await logService.GrabarLogUsuarioVinculado(guild, member, anilistUser.SiteUrl, aprobadaManualmente);
    }

    public async Task<ServerScoresView> GetServerScoresAsync(DiscordGuild guild, AnilistMedia media, bool includeUsersWithoutScore)
    {
        Dictionary<int, string> porAnilistId = [];
        foreach (UsuarioAnilist usuario in await usuariosRepository.GetVinculados())
        {
            if (!guild.Members.TryGetValue((ulong)usuario.UserId, out DiscordMember? miembro)
                || !rangoRoles.RangoAPartirDe(guild, miembro, RangoEnum.Miembro, true))
                continue;

            if (AnilistProfileUrl.TryGetUserId(usuario.AnilistURL, out int anilistId))
                porAnilistId[anilistId] = miembro.DisplayName;
        }

        ServerMediaScores result = await scoreService.AggregateAsync(media, porAnilistId, includeUsersWithoutScore);
        return BuildScoresView(result, media);
    }
    
    public async Task<bool> ResponderSiAprobacionPendienteAsync(DiscordInteraction interaction)
    {
        UserApprovalAnilist? pendiente = await anilistApprovalRepository.Obtener((long)interaction.User.Id);
        if (pendiente is null) return false;

        await interaction.CreateResponseAsync(DiscordInteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Solicitud pendiente",
            Description = "Tu cuenta ya está en proceso de ser aprobada manualmente por el staff. Espera a que revisen tu solicitud.",
            Color = DiscordColor.Yellow
        }));
        return true;
    }

    public async Task<ResultadoVinculacion> ProcesarVinculacionAsync(DiscordClient client, DiscordGuild guild, DiscordUser user, string accessToken)
    {
        AnilistViewer? viewer;
        try
        {
            viewer = await anilistClient.GetViewerAsync(accessToken);
        }
        catch (AnilistApiException ex)
        {
            return ResultadoVinculacion.ConError(ex.Message);
        }

        if (viewer is null)
            return ResultadoVinculacion.ConError("Error desconocido");

        DiscordMember member = await guild.GetMemberAsync(user.Id, true);

        if (await anilistBaneadosRepository.Existe(viewer.Id))
        {
            await guild.BanMemberAsync(user.Id, TimeSpan.Zero, "Usuario baneado por AniList baneado");
            return new ResultadoVinculacion(EstadoVinculacion.Baneada);
        }

        AnilistUser anilistUser = new()
        {
            Id = viewer.Id,
            Name = viewer.Name,
            SiteUrl = viewer.SiteUrl,
            AvatarMedium = viewer.AvatarMedium,
            BannerImage = viewer.BannerImage
        };

        IReadOnlyList<MotivoAprobacionDetalle> motivosAprobacion = AnilistApprovalPolicy.Evaluar(
            await usuariosRepository.GetVinculados(),
            user.Id, viewer.Id,
            user.CreationTimestamp, viewer.CreatedAt,
            limpiezaSettings.CuentaNuevaMeses, DateTimeOffset.UtcNow);

        if (motivosAprobacion.Count > 0)
        {
            List<string> lineas = [];
            foreach (MotivoAprobacionDetalle r in motivosAprobacion)
            {
                if (r.Motivo == MotivoAprobacion.PosibleMulticuenta)
                {
                    DiscordMember? otroMiembro = await TryGetMemberAsync(guild, (ulong)r.OtroMiembroId!.Value);
                    string otroNombre = otroMiembro?.DisplayName ?? "desconocido";
                    lineas.Add($"Su AniList ya está vinculado a otro miembro activo ({Formatter.InlineCode(otroNombre)} | Id: {Formatter.InlineCode(((ulong)r.OtroMiembroId.Value).ToString())}), posible multicuenta");
                }
                else if (r.Motivo == MotivoAprobacion.DiscordReciente)
                    lineas.Add($"Su cuenta de Discord es muy reciente (creada el {user.CreationTimestamp:dd/MM/yyyy})");
                else if (r.Motivo == MotivoAprobacion.AnilistReciente)
                    lineas.Add($"Su cuenta de AniList es muy reciente (creada el {viewer.CreatedAt.ToLocalTime():dd/MM/yyyy})");
            }
            string motivos = string.Concat(lineas.Select(m => $"- {m}\n"));

            DiscordButtonComponent aprobar = new(DiscordButtonStyle.Success, $"sync-true-{user.Id}", "Aprobar");
            DiscordButtonComponent kick = new(DiscordButtonStyle.Danger, $"sync-kick-{user.Id}", "Kick");
            DiscordButtonComponent ban = new(DiscordButtonStyle.Danger, $"sync-ban-{user.Id}", "Ban");

            DiscordMessageBuilder msgBuilderApproval = new DiscordMessageBuilder()
                .AddEmbed(new DiscordEmbedBuilder
                {
                    Color = DiscordColor.Yellow,
                    Title = "Vinculacion de AniList pendiente de aprobación",
                    Description =
                        $"La vinculacion de {Formatter.InlineCode(member.DisplayName)} | Id: {Formatter.InlineCode(user.Id.ToString())} ({Formatter.MaskedUrl("AniList", new Uri(viewer.SiteUrl))}) debe ser aprobada manualmente por los siguientes motivos:\n{motivos}",
                })
                .AddActionRowComponent(aprobar, kick, ban);

            DiscordMessage mensajeAprobacion = await guild.Channels[config.Channels.Moderacion].SendMessageAsync(msgBuilderApproval);

            UserApprovalAnilist userApproval = new()
            {
                IdDiscord = (long)user.Id,
                IdAnilist = viewer.Id,
                Name = viewer.Name,
                SiteUrl = viewer.SiteUrl,
                Avatar = viewer.AvatarMedium ?? string.Empty,
                Banner = viewer.BannerImage ?? string.Empty,
                MessageId = (long)mensajeAprobacion.Id
            };

            await anilistApprovalRepository.Upsert(userApproval);

            return new ResultadoVinculacion(EstadoVinculacion.PendienteAprobacion);
        }

        await TerminarVinculacion(client, user, member, guild, anilistUser, false);
        return new ResultadoVinculacion(EstadoVinculacion.Vinculada);
    }

    /// <summary>
    /// De la lista de challenges indicada, devuelve aquellos en cuyo post de AniList el usuario
    /// (<paramref name="anilistUserId"/>) dejó un reply, es decir, los que está realizando.
    /// </summary>
    public async Task<List<Challenge>> ChallengesPostsFromMemberAsync(int anilistUserId, IReadOnlyList<Challenge> challenges)
    {
        Dictionary<int, IReadOnlyList<int>> repliesPorPost = [];
        List<int> sinCache = [];
        foreach (Challenge challenge in challenges)
        {
            if (!AnilistActivityUrl.TryGetActivityId(challenge.Link, out int activityId)) continue;

            if (challengePostsState.TryGet(activityId, out IReadOnlyList<int> cached))
                repliesPorPost[activityId] = cached;
            else
                sinCache.Add(activityId);
        }

        if (sinCache.Count > 0)
        {
            IReadOnlyDictionary<int, IReadOnlyList<int>> consultados = await anilistClient.GetActivitiesReplyUserIdsAsync(sinCache);
            foreach (int activityId in sinCache.Distinct())
            {
                IReadOnlyList<int> replyUserIds = consultados.GetValueOrDefault(activityId) ?? [];
                challengePostsState.Set(activityId, replyUserIds);
                repliesPorPost[activityId] = replyUserIds;
            }
        }

        return challenges
            .Where(x => AnilistActivityUrl.TryGetActivityId(x.Link, out int activityId)
                        && repliesPorPost.TryGetValue(activityId, out IReadOnlyList<int>? replyUserIds)
                        && replyUserIds.Contains(anilistUserId))
            .ToList();
    }

    /// <summary>
    /// Usuarios del servidor (con AniList vinculado) que dejaron un reply en el post del challenge,
    /// es decir, los que están participando en él.
    /// </summary>
    public async Task<List<UsuarioAnilist>> PostsFromChallengeAsync(Challenge challenge)
    {
        List<UsuarioAnilist> ret = [];
        if (!AnilistActivityUrl.TryGetActivityId(challenge.Link, out int activityId)) return ret;

        List<UsuarioAnilist> vinculados = await usuariosRepository.GetVinculados();
        IReadOnlyList<int> replyUserIds = await GetActivityReplyUserIdsCachedAsync(activityId);
        foreach (int replyUserId in replyUserIds)
        {
            UsuarioAnilist? usuario = vinculados.Find(x =>
                AnilistProfileUrl.TryGetUserId(x.AnilistURL, out int id) && id == replyUserId);

            if (usuario is not null && !ret.Contains(usuario))
                ret.Add(usuario);
        }

        return ret;
    }

    /// <summary>
    /// Devuelve los ids de usuario que respondieron al post, usando la cache compartida
    /// (<see cref="ChallengePostsState"/>) y consultando a AniList solo si no hay un valor vigente.
    /// </summary>
    private async Task<IReadOnlyList<int>> GetActivityReplyUserIdsCachedAsync(int activityId)
    {
        if (challengePostsState.TryGet(activityId, out IReadOnlyList<int> cached))
            return cached;

        IReadOnlyList<int> replyUserIds = await anilistClient.GetActivityReplyUserIdsAsync(activityId);
        challengePostsState.Set(activityId, replyUserIds);
        return replyUserIds;
    }

    private static async Task<DiscordMember?> TryGetMemberAsync(DiscordGuild guild, ulong userId)
    {
        try
        {
            return await guild.GetMemberAsync(userId);
        }
        catch (NotFoundException)
        {
            return null;
        }
    }

    private static ServerScoresView BuildScoresView(ServerMediaScores result, AnilistMedia media)
    {
        List<string> conScore = result.Scored
            .OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(m =>
            {
                string link = Formatter.MaskedUrl(m.DisplayName, new Uri(m.Entry.UserSiteUrl));
                string score = AnilistMediaFormatter.UserScore(m.Entry);
                return m.Entry.Status == "COMPLETED"
                    ? $"{link} - {score}"
                    : $"{link} - {score} {Formatter.InlineCode($"{m.Entry.Status} - Progreso: {FormatProgreso(media, m.Entry.Progress)}")}";
            })
            .ToList();

        List<string> sinScore = result.Unscored
            .OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(m =>
            {
                string link = Formatter.MaskedUrl(m.DisplayName, new Uri(m.Entry.UserSiteUrl));
                return $"{link} - {Formatter.InlineCode($"{m.Entry.Status} - Progreso: {FormatProgreso(media, m.Entry.Progress)}")}";
            })
            .ToList();

        return new ServerScoresView(conScore.Count > 0 ? result.Average100 : null, conScore, sinScore);
    }

    private static string FormatProgreso(AnilistMedia media, int? progress)
    {
        string actual = (progress ?? 0).ToString();
        int? total = media.Episodes ?? media.Chapters;
        return total is { } t ? $"{actual}/{t}" : actual;
    }
}

/// <summary>
/// Notas de un media ordenadas por XP del servidor (mayor a menor), listas para renderizar. Cada
/// entrada de <see cref="ConScore"/>/<see cref="SinScore"/> ya es el texto final de esa línea.
/// </summary>
public enum EstadoVinculacion
{
    Vinculada,
    PendienteAprobacion,
    Baneada,
    Error
}

public sealed record ResultadoVinculacion(EstadoVinculacion Estado, string? Error = null)
{
    public static ResultadoVinculacion ConError(string error) => new(EstadoVinculacion.Error, error);
}

public sealed record ServerScoresView(double? Average100, IReadOnlyList<string> ConScore, IReadOnlyList<string> SinScore)
{
    public bool IsEmpty => ConScore.Count == 0 && SinScore.Count == 0;
}