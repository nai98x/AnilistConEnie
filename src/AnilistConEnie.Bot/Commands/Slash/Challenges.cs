using System.ComponentModel;
using System.Globalization;
using AnilistConEnie.Application.Anilist;
using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Commands.Framework.AutoComplete;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Commands.Framework.Checks;
using AnilistConEnie.Bot.Commands.Framework.Choices;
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
    ChallengeEditorPanel challengeEditorPanel,
    BotConfiguration config)
{
    [Command("set")]
    [Description("Crea un challenge o edita uno existente (Staff)")]
    [RequireKamiSama]
    public async Task Set(
        SlashCommandContext ctx,
        [Parameter("Modo")] [Description("Crear un challenge nuevo o editar uno existente")] ModoChallengeSet modo)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await challengeEditorPanel.EjecutarAsync(ctx, modo == ModoChallengeSet.Crear);
    }

    [Command("lista")]
    [Description("Permite ver los challenges del servidor")]
    public async Task Lista(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<Challenge> challenges = await challengesRepository.GetLista();
        List<ChallengeCategoria> categorias = await challengesRepository.GetCategorias();

        (string Id, string Label, IReadOnlyList<DiscordEmbed> Paginas) Tab(
            string id, string label, string titulo, IEnumerable<Challenge> lista, DiscordColor color, bool porVencimiento = false)
        {
            List<GrupoCategoria> grupos = ChallengeListado.PorCategoria(lista, categorias, porVencimiento);
            List<string> paginas = grupos.Count == 0
                ? ["(Ningún challenge en esta categoría)"]
                : ChallengeFormatter.PaginasPorCategoria(grupos, LineasPorPagina);
            DiscordEmbedBuilder plantilla = new DiscordEmbedBuilder().WithTitle(titulo).WithColor(color);
            return (id, label, DiscordInteractivity.GenerarPaginas(paginas, plantilla));
        }

        await DiscordInteractivity.SwitchTabsPaginadoAsync(ctx,
        [
            Tab("tiempo-limitado", "Por tiempo limitado", "Challenges por tiempo limitado",
                challenges.Where(x => x.Disponible && x.Vencimiento is not null), DiscordColor.Yellow, porVencimiento: true),
            Tab("sin-limite", "Sin límite de tiempo", "Challenges sin límite de tiempo",
                challenges.Where(x => x.Disponible && x.Vencimiento is null), DiscordColor.Green),
            Tab("no-disponibles", "No disponibles", "Challenges no disponibles",
                challenges.Where(x => !x.Disponible), DiscordColor.Red)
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
                descTerminados += $"- {member.DisplayName}{veces} - **XP:** {x.Xp.ToSpanish()} {umaPoints}\n";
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

            List<ChallengeCategoria> categorias = await challengesRepository.GetCategorias();
            List<UsuarioBadge> badgesUsuario = await challengesRepository.GetBadgesUsuario(usuario.Id);
            Dictionary<string, string> miniaturas = BadgesUsuario.MiniaturaPorChallenge(badgesUsuario, await challengesRepository.GetBadgesPrincipales());

            DiscordComponent Item(Challenge challenge, string categoria, string detalle)
            {
                string texto = $"**[{challenge.Nombre}]({challenge.Link})**\n-# {categoria}{(detalle.Length > 0 ? $" · {detalle}" : string.Empty)}";
                return miniaturas.TryGetValue(challenge.Nombre, out string? url)
                    ? new DiscordSectionComponent(texto, new DiscordThumbnailComponent(url))
                    : new DiscordTextDisplayComponent(texto);
            }

            List<DiscordComponent> Items(IEnumerable<Challenge> lista, Func<Challenge, string> detalle) =>
                [.. ChallengeListado.EnOrden(lista, c => c, categorias, porVencimiento: true).Select(x => Item(x.Item, x.Categoria, detalle(x.Item)))];

            static string Vencimiento(Challenge c) => c.Disponible && c.Vencimiento is { } v
                ? $"hasta {v.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}"
                : string.Empty;

            string titulo = $"## Challenges de {usuario.DisplayName}";
            long xpTotal = challengesUsuario.Sum(x => (long)x.Xp);

            List<DiscordComponent> completados = [.. ChallengeListado.EnOrden(challengesUsuario, x => x.Challenge, categorias)
                .Select(x =>
                {
                    string veces = x.Item.Challenge.MaxCompletados > 1 ? $"{x.Item.Completados}/{x.Item.Challenge.MaxCompletados} veces · " : string.Empty;
                    return Item(x.Item.Challenge, x.Categoria, $"{veces}{x.Item.Xp.ToSpanish()} XP");
                })];

            HashSet<string> conPost = [.. enCurso.Select(c => c.Nombre)];
            List<DiscordComponent> noDisponibles = Items(
                enCurso.Where(c => !c.Disponible).Concat(sinPostNoDisponibles),
                c => conPost.Contains(c.Nombre) ? "Post realizado" : "Post no creado");

            List<GrupoBadges> gruposBadges = BadgesUsuario.PorCategoria(badgesUsuario, categorias);
            List<DiscordComponent> codigoAnilist = [.. BadgesUsuario.PaginasCodigo(gruposBadges, CaracteresCodigoPorPagina)
                .Select(p => new DiscordTextDisplayComponent($"```\n{p}\n```"))];

            DiscordColor color = DiscordEmojiHelper.GetColor();

            await DiscordInteractivity.SwitchTabsContainerV2Async(ctx,
            [
                new TabV2("completados", "Completados",
                    $"{titulo}\n**Completados** · {challengesUsuario.Count.ToSpanish()} · Total de XP obtenida: **{xpTotal.ToSpanish()}** {umaPoints}",
                    completados, "(Ningún challenge completado)", color),
                new TabV2("en-curso", "En curso", $"{titulo}\n**En curso** · post publicado, falta completarlo",
                    Items(enCurso.Where(c => c.Disponible), Vencimiento), "(Ningún challenge en curso)", color),
                new TabV2("no-inscritos", "No inscritos", $"{titulo}\n**No inscritos** · disponibles sin post publicado",
                    Items(sinPostDisponibles, Vencimiento), "(Ningún challenge pendiente de hacer el post)", color),
                new TabV2("no-disponibles", "No disponibles", $"{titulo}\n**No disponibles** · ya cerrados",
                    noDisponibles, "(Ningún challenge no disponible)", DiscordColor.Red),
                new TabV2("badges", "Badges AniList",
                    $"{titulo}\n**Badges para AniList** · {badgesUsuario.Count.ToSpanish()} badge(s). Copia el bloque y pégalo en tu perfil" +
                    (codigoAnilist.Count > 1 ? "; si hay varias páginas, pégalas en orden, una debajo de otra." : "."),
                    codigoAnilist, "(Ningún badge asignado)", color)
            ], porPagina: ItemsPorPaginaUsuario);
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

        int? completados = await challengesRepository.SetUsuarioChallenge(challenge, usuario.Id, xp, ctx.Interaction.CreationTimestamp,
            [.. badges.Select(x => x.Id)]);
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
            builder.AddEmbed(new DiscordEmbedBuilder { Color = DiscordColor.Blurple, ImageUrl = badge.Url }
                .WithFooter(BadgesUsuario.CodigoAnilist(badge.Url)));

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
        const string customId = $"{ChallengeEditorPanel.PrefijoComponentes}badges";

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

    private const int LineasPorPagina = 20;

    // Discord admite hasta 4000 caracteres de texto por mensaje con Components V2; se deja margen para el
    // encabezado y las marcas del bloque de código.
    private const int CaracteresCodigoPorPagina = 3500;

    private const int ItemsPorPaginaUsuario = 8;

    private static IReadOnlyList<DiscordEmbed> Paginas(string descripcion, DiscordEmbedBuilder plantilla) =>
        DiscordInteractivity.GenerarPaginasPorLineas(descripcion.TrimEnd('\n'), LineasPorPagina, plantilla);
}
