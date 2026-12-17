using System.ComponentModel;
using System.Globalization;
using AnilistConEnie.Application.Anilist;
using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Bot.Commands.Framework.AutoComplete;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Commands.Framework.Checks;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.ArgumentModifiers;
using DSharpPlus.Commands.ContextChecks;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Interactivity;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Observabilidad;

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("challenges")]
[Description("Comandos de los challenges del servidor")]
//[TestCommand]
public class Challenges(
    IChallengesRepository challengesRepository,
    IUsuariosRepository usuariosRepository,
    IXpUsuariosRepository xpUsuariosRepository,
    GuildMaintenanceService guildMaintenanceService,
    AnilistService anilistService,
    DiscordBotService discordBotService,
    DiscordLogService logService,
    InteractivityExtension interactivity,
    BotConfiguration config)
{
    private const int MaxBadgesPorChallenge = 9;

    [Command("set")]
    [Description("Agrega o modifica un challenge (Staff)")]
    [RequireKamiSama]
    public async Task Set(
        SlashCommandContext ctx,
        [Parameter("Nombre")] [Description("Nombre del challenge")] string nombre,
        [Parameter("Link")] [Description("Link del challenge")] string link,
        [Parameter("Disponible")] [Description("Si el challenge se puede realizar")] bool disponible,
        [Parameter("Vencimiento")] [Description("Vencimiento del challenge (dd/MM/yyyy)")] string? vencimiento = null,
        [Parameter("Veces")] [Description("Cuantas veces puede completarlo un mismo usuario (por defecto 1)")] [MinMaxValue(minValue: 1)] int veces = 1)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        string dispStr = disponible ? "Disponible" : "No disponible";
        DateTime? fechaVencimiento = null;

        if (!string.IsNullOrEmpty(vencimiento))
        {
            if (!DateTime.TryParseExact(vencimiento, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime fchVnc))
            {
                await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(ErrorEmbed.De($"Fecha `{vencimiento}` invalida (debe ser dd/MM/yyyy)")));
                return;
            }

            fechaVencimiento = new DateTime(fchVnc.Year, fchVnc.Month, fchVnc.Day, 5, 0, 0, DateTimeKind.Utc);
        }

        await challengesRepository.Upsert(nombre, link, disponible, fechaVencimiento, veces);

        string vecesStr = veces > 1 ? $" (completable {veces} veces)" : string.Empty;

        await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Nuevo challenge creado",
            Description = $"[{nombre}]({link}) ({dispStr}){vecesStr}",
            Color = DiscordColor.Green
        }));
    }

    [Command("lista")]
    [Description("Permite ver los challenges del servidor")]
    public async Task Lista(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<Challenge> challenges = await challengesRepository.GetLista();

        (string Id, string Label, IReadOnlyList<DiscordEmbed> Paginas) Tab(string id, string label, string titulo, List<Challenge> lista, DiscordColor color)
        {
            string desc = lista.Count == 0 ? "(Ningún challenge en esta categoría)" : ChallengeFormatter.Lineas(lista);
            DiscordEmbedBuilder plantilla = new DiscordEmbedBuilder().WithTitle(titulo).WithColor(color);
            return (id, label, Paginas(desc, plantilla));
        }

        await DiscordInteractivity.SwitchTabsPaginadoAsync(ctx,
        [
            Tab("tiempo-limitado", "Por tiempo limitado", "Challenges por tiempo limitado",
                challenges.Where(x => x.Disponible && x.Vencimiento is not null).OrderBy(x => x.Vencimiento).ToList(), DiscordColor.Yellow),
            Tab("sin-limite", "Sin límite de tiempo", "Challenges sin límite de tiempo",
                challenges.Where(x => x.Disponible && x.Vencimiento is null).ToList(), DiscordColor.Green),
            Tab("no-disponibles", "No disponibles", "Challenges no disponibles",
                challenges.Where(x => !x.Disponible).ToList(), DiscordColor.Red)
        ]);
    }

    [Command("ver")]
    [Description("Permite ver los usuarios que han completado un challenge")]
    public async Task Ver(
        SlashCommandContext ctx,
        [Parameter("Challenge")] [Description("Challenge a elegir")] [SlashAutoCompleteProvider<ChallengesAutoCompleteProvider>] string challenge)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<Challenge> challenges = await challengesRepository.GetLista();
        Challenge? challengeData = challenges.Find(x => x.Nombre == challenge);
        if (challengeData is null)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"No existe el challenge `{challenge}`")));
            return;
        }

        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

        List<ChallengeCompletado> completaron = await challengesRepository.GetListaUsuariosCompletaron(challenge);
        string descTerminados = "(Ningún usuario ha completado este challenge)";
        if (completaron.Count > 0)
        {
            descTerminados = string.Empty;
            foreach (ChallengeCompletado x in completaron)
            {
                if (!ctx.Guild!.Members.TryGetValue((ulong)x.UserId, out DiscordMember? member)) continue;

                string veces = challengeData.MaxCompletados > 1 ? $" ({x.Completados}/{challengeData.MaxCompletados})" : string.Empty;
                descTerminados += $"- {member.DisplayName}{veces} - **XP:** {x.Xp} {umaPoints}\n";
            }
        }

        DiscordEmbedBuilder embedTerminados = new DiscordEmbedBuilder()
            .WithTitle($"Usuarios que completaron el {challenge}")
            .WithColor(DiscordColor.Green);

        List<UsuarioAnilist> participantes;
        try
        {
            participantes = await anilistService.PostsFromChallengeAsync(challengeData);
        }
        catch (AnilistServerErrorException)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(AnilistErrorEmbed.NoDisponible()));
            return;
        }

        List<UsuarioAnilist> pendientes = ChallengeProgreso.Pendientes(participantes, completaron, challengeData.MaxCompletados);

        string descPendientes = "(Ningún usuario tiene pendiente este challenge)";
        if (pendientes.Count > 0)
        {
            descPendientes = string.Empty;
            foreach (UsuarioAnilist x in pendientes)
            {
                if (ctx.Guild!.Members.TryGetValue((ulong)x.UserId, out DiscordMember? member))
                    descPendientes += $"- {member.DisplayName}\n";
            }
        }

        DiscordEmbedBuilder embedPendientes = new();
        if (challengeData.Disponible)
        {
            embedPendientes.WithTitle($"Usuarios que están haciendo el {challenge}");
            embedPendientes.WithColor(DiscordColor.Yellow);
        }
        else
        {
            embedPendientes.WithTitle($"Usuarios que no pudieron realizar el {challenge}");
            embedPendientes.WithColor(DiscordColor.Red);
        }

        List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge);

        await DiscordInteractivity.SwitchTabsPaginadoAsync(ctx,
        [
            ("completados", "Completados", Paginas(descTerminados, embedTerminados)),
            ("pendientes", "Pendientes", Paginas(descPendientes, embedPendientes)),
            ("badges", "Badges", PaginasBadges(challenge, badges))
        ]);
    }

    private static IReadOnlyList<DiscordEmbed> PaginasBadges(string challenge, List<ChallengeBadge> badges)
    {
        if (badges.Count == 0)
        {
            return [new DiscordEmbedBuilder()
                .WithTitle($"Badges del {challenge}")
                .WithDescription("(Este challenge no tiene badges cargados)")
                .WithColor(DiscordColor.Blurple)
                .Build()];
        }

        return badges.Select((x, i) =>
        {
            DiscordEmbedBuilder embed = new DiscordEmbedBuilder()
                .WithTitle($"Badges del {challenge}")
                .WithImageUrl(x.Url)
                .WithColor(DiscordColor.Blurple);
            if (badges.Count > 1) embed.WithFooter($"{ChallengeBadges.Etiqueta(i)}/{badges.Count}");
            return embed.Build();
        }).ToList();
    }

    [Command("usuario")]
    [Description("Ve los challenges de un usuario")]
    public async Task Usuario(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("Usuario a consultar challenges")] DiscordMember usuario)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Procesando...",
            Description = $"Consultando los challenges de {usuario.Mention}.",
            Color = DiscordColor.Blurple
        }));

        try
        {
            UsuarioAnilist? userAnilist = await usuariosRepository.GetPerfil(usuario.Id);
            if (userAnilist is null || !AnilistProfileUrl.TryGetUserId(userAnilist.AnilistURL, out int anilistUserId))
            {
                await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"{usuario.Mention} no tiene un AniList vinculado")));
                return;
            }

            DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

            List<UsuarioChallenge> challengesUsuario = await challengesRepository.GetChallengesUsuario(usuario.Id);
            List<Challenge> todos = await challengesRepository.GetLista();
            List<Challenge> noCompletados = ChallengeProgreso.NoCompletados(todos, challengesUsuario);
            List<Challenge> enCurso = await anilistService.ChallengesPostsFromMemberAsync(anilistUserId, noCompletados);
            (List<Challenge> sinPostDisponibles, List<Challenge> sinPostNoDisponibles) = ChallengeProgreso.SinPost(noCompletados, enCurso);

            string descCompletados = "(Ningún challenge completado)";
            if (challengesUsuario.Count > 0)
            {
                long xpTotal = challengesUsuario.Sum(x => (long)x.Xp);
                descCompletados = $"Total de XP obtenida: **{xpTotal}** {umaPoints}\n\n";
                foreach (UsuarioChallenge x in challengesUsuario)
                {
                    string veces = x.Challenge.MaxCompletados > 1 ? $" ({x.Completados}/{x.Challenge.MaxCompletados})" : string.Empty;
                    descCompletados += $"[{x.Challenge.Nombre}]({x.Challenge.Link}){veces} - {x.Xp}\n";
                }
            }

            DiscordEmbedBuilder embedCompletados = new DiscordEmbedBuilder()
                .WithTitle($"Challenges completados por {usuario.DisplayName}")
                .WithColor(DiscordEmojiHelper.GetColor());

            string descEnCurso = enCurso.Count > 0
                ? ChallengeFormatter.ChunkIfDisponibles(enCurso, true)
                : "(Ningún challenge en curso)";

            DiscordEmbedBuilder embedEnCurso = new DiscordEmbedBuilder()
                .WithTitle($"Challenges en curso por {usuario.DisplayName}")
                .WithColor(DiscordEmojiHelper.GetColor());

            string descSinPost = "(Ningún challenge pendiente de hacer el post)";
            if (sinPostDisponibles.Count > 0)
            {
                descSinPost = string.Empty;
                foreach (Challenge x in sinPostDisponibles)
                    descSinPost += $"[{x.Nombre}]({x.Link})\n";
            }

            DiscordEmbedBuilder embedSinPost = new DiscordEmbedBuilder()
                .WithTitle($"Challenges sin posts publicados de {usuario.DisplayName}")
                .WithColor(DiscordEmojiHelper.GetColor());

            string descNoDisponibles = "**Post realizado:**\n";
            descNoDisponibles += ChallengeFormatter.ChunkIfDisponibles(enCurso, false);
            descNoDisponibles += "**Post no creado:**\n";
            if (sinPostNoDisponibles.Count > 0)
            {
                foreach (Challenge x in sinPostNoDisponibles)
                    descNoDisponibles += $"[{x.Nombre}]({x.Link})\n";
            }
            else
            {
                descNoDisponibles += "(Ningún challenge no disponible)\n";
            }

            DiscordEmbedBuilder embedNoDisponibles = new DiscordEmbedBuilder()
                .WithTitle($"Challenges no disponibles de {usuario.DisplayName}")
                .WithColor(DiscordColor.Red);

            await DiscordInteractivity.SwitchTabsPaginadoAsync(ctx,
            [
                ("completados", "Completados", Paginas(descCompletados, embedCompletados)),
                ("en-curso", "En curso", Paginas(descEnCurso, embedEnCurso)),
                ("no-inscritos", "No inscritos", Paginas(descSinPost, embedSinPost)),
                ("no-disponibles", "No disponibles", Paginas(descNoDisponibles, embedNoDisponibles))
            ]);
        }
        catch (AnilistServerErrorException)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(AnilistErrorEmbed.NoDisponible()));
        }
        catch (Exception ex)
        {
            await logService.LogException(ctx.Guild!, ex, $"Challenges de {usuario.DisplayName}");
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle($"Error obteniendo challenges de {usuario.DisplayName}")
                .WithDescription("Ocurrió un error inesperado. Prueba de nuevo en unos minutos.")
                .WithColor(DiscordColor.Red)));
        }
    }

    [Command("completar")]
    [Description("Agrega un challenge a un usuario (Staff)")]
    [RequireStaff]
    public async Task Completar(
        SlashCommandContext ctx,
        [Parameter("Challenge")] [Description("Challenge a elegir")] [SlashAutoCompleteProvider<ChallengesAutoCompleteProvider>] string challenge,
        [Parameter("Usuario")] [Description("Usuario que completo el challenge")] DiscordUser usuario,
        [Parameter("Xp")] [Description("XP recibida por completarlo")] [MinMaxValue(minValue: 0)] int xp)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        if (usuario.IsBot)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("Un bot no puede completar challenges.")));
            return;
        }

        List<Challenge> challenges = await challengesRepository.GetLista();
        Challenge? challengeData = challenges.Find(x => x.Nombre == challenge);
        if (challengeData is null)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"No existe el challenge `{challenge}`")));
            return;
        }

        List<UsuarioChallenge> yaCompletados = await challengesRepository.GetChallengesUsuario(usuario.Id);
        UsuarioChallenge? previo = yaCompletados.Find(x => x.Challenge.Nombre == challenge);
        if (previo is not null && previo.Completados >= challengeData.MaxCompletados)
        {
            string veces = challengeData.MaxCompletados > 1 ? $" las {challengeData.MaxCompletados} veces" : string.Empty;
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"{usuario.Mention} ya tiene completado el challenge `{challenge}`{veces}, no se vuelve a dar XP.")));
            return;
        }

        List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge);
        bool huboEleccion = ChallengeBadges.RequiereEleccion(badges);
        if (huboEleccion)
        {
            List<ChallengeBadge>? elegidos = await ElegirBadgesAsync(ctx, challenge, usuario, badges);
            if (elegidos is null)
            {
                await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"Se agotó el tiempo para elegir los badges. No se registró el challenge `{challenge}` para {usuario.Mention}.")));
                return;
            }

            badges = elegidos;
        }

        int? completados = await challengesRepository.SetUsuarioChallenge(challenge, usuario.Id, xp, ctx.Interaction.CreationTimestamp);
        if (completados is null)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"No se pudo registrar el challenge `{challenge}` para {usuario.Mention}. Intenta de nuevo.")));
            return;
        }

        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

        string progreso = challengeData.MaxCompletados > 1 ? $" ({completados}/{challengeData.MaxCompletados})" : string.Empty;

        DiscordFollowupMessageBuilder builder = new DiscordFollowupMessageBuilder()
            .WithContent(usuario.Mention)
            .AddMention(new UserMention(usuario.Id))
            .AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Challenges completado",
                Description = $"¡Felicitaciones {usuario.Mention}! Completaste el `{challenge}`{progreso} y ganaste **{xp} {umaPoints} de xp**.",
                Color = DiscordColor.Green,
                Thumbnail = new DiscordEmbedBuilder.EmbedThumbnail
                {
                    Url = "https://media.discordapp.net/attachments/862568630365323264/990747470508204032/unknown.png"
                }
            });

        foreach (ChallengeBadge badge in badges)
            builder.AddEmbed(new DiscordEmbedBuilder { Color = DiscordColor.Blurple, ImageUrl = badge.Url });

        await ctx.FollowupAsync(builder);

        if (huboEleccion)
            await ctx.DeleteResponseAsync();

        if (ctx.Guild!.Members.TryGetValue(usuario.Id, out DiscordMember? miembro)
            && await xpUsuariosRepository.Obtener(usuario.Id) is { } xpActual)
        {
            await logService.IntentarAsync(ctx.Guild, $"Challenge completado - rango de {usuario.Id}",
                () => guildMaintenanceService.SincronizarRango(ctx.Guild, miembro, xpActual.Total));
        }
    }

    private async Task<List<ChallengeBadge>?> ElegirBadgesAsync(SlashCommandContext ctx, string challenge, DiscordUser usuario, List<ChallengeBadge> badges)
    {
        const string customId = "challenge-badges";

        DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Elige los badges obtenidos")
                .WithDescription($"Selecciona los badges del `{challenge}` que le corresponden a {usuario.Mention}.")
                .WithColor(DiscordColor.Blurple));

        for (int i = 0; i < badges.Count; i++)
            builder.AddEmbed(new DiscordEmbedBuilder().WithTitle(ChallengeBadges.Etiqueta(i)).WithImageUrl(badges[i].Url).WithColor(DiscordColor.Blurple));

        builder.AddActionRowComponent(new DiscordSelectComponent(customId, "Badges obtenidos",
            badges.Select((_, i) => new DiscordSelectComponentOption(ChallengeBadges.Etiqueta(i), i.ToString(CultureInfo.InvariantCulture))),
            minOptions: 1, maxOptions: badges.Count));

        DiscordMessage mensaje = await ctx.EditResponseAsync(builder);

        InteractivityResult<ComponentInteractionCreatedEventArgs> resultado =
            await interactivity.WaitForSelectAsync(mensaje, ctx.User, customId, TimeSpan.FromMinutes(3)).EsperandoUsuario();

        if (resultado.TimedOut) return null;

        await resultado.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

        return ChallengeBadges.Elegidos(badges, resultado.Result.Values);
    }

    [Command("badge-agregar")]
    [Description("Agrega un badge a un challenge (Staff)")]
    [RequireKamiSama]
    public async Task BadgeAgregar(
        SlashCommandContext ctx,
        [Parameter("Challenge")] [Description("Challenge a elegir")] [SlashAutoCompleteProvider<ChallengesAutoCompleteProvider>] string challenge,
        [Parameter("Url")] [Description("URL de la imagen del badge")] string url)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(ErrorEmbed.De($"La URL {Formatter.InlineCode(url)} no es válida (debe empezar con http:// o https://).")));
            return;
        }

        List<ChallengeBadge> existentes = await challengesRepository.GetBadges(challenge);
        if (ChallengeBadges.EstaCargado(existentes, url))
        {
            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(ErrorEmbed.De($"El challenge `{challenge}` ya tiene ese badge cargado.")));
            return;
        }

        if (ChallengeBadges.AlcanzoMaximo(existentes, MaxBadgesPorChallenge))
        {
            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(ErrorEmbed.De($"El challenge `{challenge}` ya tiene el máximo de {MaxBadgesPorChallenge} badges.")));
            return;
        }

        if (!await challengesRepository.AgregarBadge(challenge, url))
        {
            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(ErrorEmbed.De($"No existe el challenge `{challenge}`")));
            return;
        }

        await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Badge agregado")
            .WithDescription($"`{challenge}` ({existentes.Count + 1} badge(s) en total)")
            .WithImageUrl(url)
            .WithColor(DiscordColor.Green)));
    }

    [Command("badge-quitar")]
    [Description("Quita un badge de un challenge (Staff)")]
    [RequireKamiSama]
    public async Task BadgeQuitar(
        SlashCommandContext ctx,
        [Parameter("Challenge")] [Description("Challenge a elegir")] [SlashAutoCompleteProvider<ChallengesAutoCompleteProvider>] string challenge,
        [Parameter("Badge")] [Description("Badge a quitar")] [SlashAutoCompleteProvider<ChallengeBadgesAutoCompleteProvider>] string badge)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge);
        ChallengeBadge? elegido = long.TryParse(badge, NumberStyles.None, CultureInfo.InvariantCulture, out long badgeId)
            ? badges.Find(x => x.Id == badgeId)
            : null;

        if (elegido is null || !await challengesRepository.QuitarBadge(challenge, elegido.Id))
        {
            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(ErrorEmbed.De($"No se encontró ese badge en el challenge `{challenge}`. Elígelo de la lista de sugerencias.")));
            return;
        }

        await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Badge quitado")
            .WithDescription($"`{challenge}` ({badges.Count - 1} badge(s) restantes)")
            .WithImageUrl(elegido.Url)
            .WithColor(DiscordColor.Green)));
    }

    private const int LineasPorPagina = 20;

    private static IReadOnlyList<DiscordEmbed> Paginas(string descripcion, DiscordEmbedBuilder plantilla) =>
        DiscordInteractivity.GenerarPaginasPorLineas(descripcion.TrimEnd('\n'), LineasPorPagina, plantilla);
}
