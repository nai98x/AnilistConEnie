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

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("challenges")]
[Description("Comandos de los challenges del servidor")]
//[TestCommand]
public class Challenges(
    IChallengesRepository challengesRepository,
    IXpUsuariosRepository xpUsuariosRepository,
    GuildMaintenanceService guildMaintenanceService,
    AnilistService anilistService,
    ChallengesUsuarioService challengesUsuarioService,
    DiscordBotService discordBotService,
    DiscordLogService logService,
    InteractivityExtension interactivity,
    ChallengeEditorPanel challengeEditorPanel,
    BotConfiguration config,
    ImagenesSettings imagenes)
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
                : ChallengeFormatter.PaginasPorCategoria(grupos);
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
            await ctx.ResponderErrorAsync($"No existe el challenge `{challenge}`");
            return;
        }

        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

        List<ChallengeCompletado> completaron = await challengesRepository.GetListaUsuariosCompletaron(challenge);
        List<UsuarioAnilist> sinCompletar = [];
        bool anilistDisponible = true;
        try
        {
            sinCompletar = ChallengeProgreso.Pendientes(
                await anilistService.PostsFromChallengeAsync(challengeData), completaron, challengeData.MaxCompletados);
        }
        catch (AnilistNoDisponibleException)
        {
            anilistDisponible = false;
        }

        List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge);
        string? categoria = (await challengesRepository.GetCategorias()).Find(x => x.Id == challengeData.CategoriaId)?.Nombre;

        List<DiscordComponent> completados = [];
        foreach (ChallengeCompletado x in completaron)
        {
            if (!ctx.Guild!.Members.TryGetValue((ulong)x.UserId, out DiscordMember? member)) continue;

            string veces = challengeData.MaxCompletados > 1 ? $"{x.Completados}/{challengeData.MaxCompletados} veces · " : string.Empty;
            completados.Add(FilaUsuario(member, $"{veces}{x.Xp.ToSpanish()} {umaPoints}"));
        }

        List<DiscordComponent> pendientes = [];
        foreach (UsuarioAnilist x in sinCompletar)
        {
            if (ctx.Guild!.Members.TryGetValue((ulong)x.UserId, out DiscordMember? member))
                pendientes.Add(FilaUsuario(member));
        }

        List<DiscordComponent> galerias = [.. badges
            .Select((x, i) => new DiscordMediaGalleryItem(x.Url, description: ChallengeBadges.Etiqueta(i)))
            .Chunk(MaxImagenesPorGaleria)
            .Select(x => new DiscordMediaGalleryComponent(x))];

        string estado = !challengeData.Disponible ? "No disponible"
            : challengeData.Vencimiento is { } vencimiento ? $"Hasta {vencimiento.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}"
            : "Sin límite de tiempo";
        string encabezado = $"## [{challengeData.Nombre}]({challengeData.Link})\n-# {(categoria is null ? string.Empty : $"{categoria} · ")}{estado}";

        TabV2 Tab(string id, string label, string descripcion, List<DiscordComponent> items, string vacio, DiscordColor color) =>
            new(id, label, $"{encabezado}\n{descripcion}", items, vacio, color, badges.Count > 0 ? badges[0].Url : null);

        await DiscordInteractivity.SwitchTabsContainerV2Async(ctx,
        [
            Tab("completados", $"Completados ({completados.Count})", "Usuarios que lo completaron",
                completados, "(Ningún usuario ha completado este challenge)", DiscordColor.Green),
            Tab("pendientes", anilistDisponible ? $"Pendientes ({pendientes.Count})" : "Pendientes",
                challengeData.Disponible ? "Usuarios que lo están haciendo" : "Usuarios que no pudieron completarlo",
                pendientes,
                anilistDisponible ? "(Ningún usuario tiene pendiente este challenge)" : AnilistErrorEmbed.Descripcion,
                challengeData.Disponible ? DiscordColor.Yellow : DiscordColor.Red),
            Tab("badges", $"Badges ({badges.Count})", "Badges que se obtienen al completarlo",
                galerias, "(Este challenge no tiene badges cargados)", DiscordColor.Blurple)
        ], porPagina: UsuariosPorPagina);
    }

    private static DiscordSectionComponent FilaUsuario(DiscordMember miembro, string? detalle = null) =>
        new($"**{miembro.DisplayName}**{(detalle is null ? string.Empty : $"\n{detalle}")}", new DiscordThumbnailComponent(miembro.AvatarUrlPreferido()));

    [Command("usuario")]
    [Description("Ve los challenges de un usuario")]
    public async Task Usuario(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("Usuario a consultar challenges; si lo omites, eres tú")] DiscordMember? miembro = null)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        DiscordMember usuario = miembro ?? ctx.Member!;

        await challengesUsuarioService.ResponderAsync(ctx, usuario, efimero: false);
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
            await ctx.ResponderErrorAsync("Un bot no puede completar challenges.");
            return;
        }

        List<Challenge> challenges = await challengesRepository.GetLista();
        Challenge? challengeData = challenges.Find(x => x.Nombre == challenge);
        if (challengeData is null)
        {
            await ctx.ResponderErrorAsync($"No existe el challenge `{challenge}`");
            return;
        }

        List<UsuarioChallenge> yaCompletados = await challengesRepository.GetChallengesUsuario(usuario.Id);
        UsuarioChallenge? previo = yaCompletados.Find(x => x.Challenge.Nombre == challenge);
        if (previo is not null && previo.Completados >= challengeData.MaxCompletados)
        {
            string veces = challengeData.MaxCompletados > 1 ? $" las {challengeData.MaxCompletados} veces" : string.Empty;
            await ctx.ResponderErrorAsync($"{usuario.Mention} ya tiene completado el challenge `{challenge}`{veces}, no se vuelve a dar XP.");
            return;
        }

        List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge);
        if (ChallengeBadges.RequiereEleccion(badges))
        {
            List<ChallengeBadge>? elegidos = await ElegirBadgesAsync(ctx, new EleccionBadges(
                "Elige los badges obtenidos",
                $"Selecciona los badges del `{challenge}` que le corresponden a {usuario.Mention} y confirma.",
                $"**XP:** {xp.ToSpanish()}",
                $"No se registró el challenge `{challenge}` para {usuario.Mention}.",
                badges, []));
            if (elegidos is null) return;

            badges = elegidos;
        }

        int? completados = await challengesRepository.SetUsuarioChallenge(challenge, usuario.Id, xp, ctx.Interaction.CreationTimestamp,
            [.. badges.Select(x => x.Id)]);
        if (completados is null)
        {
            await ctx.ResponderErrorAsync($"No se pudo registrar el challenge `{challenge}` para {usuario.Mention}. Intenta de nuevo.");
            return;
        }

        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

        string progreso = challengeData.MaxCompletados > 1 ? $" ({completados}/{challengeData.MaxCompletados})" : string.Empty;

        DiscordMessageBuilder builder = new DiscordMessageBuilder()
            .WithContent(usuario.Mention)
            .WithAllowedMention(new UserMention(usuario.Id))
            .AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Challenge completado",
                Description = $"¡Felicitaciones {usuario.Mention}! Completaste el `{challenge}`{progreso} y ganaste **{xp} {umaPoints} de xp**.",
                Color = DiscordColor.Green,
                Thumbnail = new DiscordEmbedBuilder.EmbedThumbnail
                {
                    Url = imagenes.Logo
                }
            }.AddField("Revisor", ctx.User.Mention));

        foreach (ChallengeBadge badge in badges)
            builder.AddEmbed(EmbedBadge(badge));

        if (await logService.IntentarAsync(ctx.Guild!, $"Challenge completado - anuncio de {usuario.Id}", () => ctx.Channel.SendMessageAsync(builder)))
            await ctx.DeleteResponseAsync();
        else
            await ctx.ResponderErrorAsync($"El challenge `{challenge}` quedó registrado para {usuario.Mention}, pero no se pudo enviar el mensaje en este canal.");

        if (ctx.Guild!.Members.TryGetValue(usuario.Id, out DiscordMember? miembro)
            && await xpUsuariosRepository.Obtener(usuario.Id) is { } xpActual)
        {
            await logService.IntentarAsync(ctx.Guild, $"Challenge completado - rango de {usuario.Id}",
                () => guildMaintenanceService.SincronizarRango(ctx.Guild, miembro, xpActual.Total));
        }
    }

    [Command("corregir_badges")]
    [Description("Corrige los badges que obtuvo un usuario en un challenge que ya completó (Staff)")]
    [RequireStaff]
    public async Task CorregirBadges(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("Usuario que completó el challenge")] DiscordUser usuario,
        [Parameter("Challenge")] [Description("Challenge completado por el usuario; elige primero el usuario")] [SlashAutoCompleteProvider<ChallengesEditablesAutoCompleteProvider>] string challenge)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<UsuarioChallenge> completados = await challengesRepository.GetChallengesUsuario(usuario.Id);
        if (completados.All(x => x.Challenge.Nombre != challenge))
        {
            await ctx.ResponderErrorAsync($"{usuario.Mention} no tiene completado el challenge `{challenge}`.");
            return;
        }

        List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge);
        List<UsuarioBadge> badgesUsuario = await challengesRepository.GetBadgesUsuario(usuario.Id);
        if (badges.Count == 0 || !ChallengeBadges.Editables(completados, badgesUsuario).Contains(challenge))
        {
            await ctx.ResponderErrorAsync($"El challenge `{challenge}` no tiene otros badges para elegir: no hay nada que corregir.");
            return;
        }

        List<ChallengeBadge> actuales = ChallengeBadges.DelUsuario(badges, badgesUsuario);
        string antes = ChallengeBadges.Etiquetas(badges, actuales);

        List<ChallengeBadge>? elegidos = await ElegirBadgesAsync(ctx, new EleccionBadges(
            "Corrige los badges obtenidos",
            $"Selecciona los badges del `{challenge}` que le corresponden a {usuario.Mention} y confirma. Su XP no cambia.",
            $"**Actuales:** {antes}",
            $"No se modificaron los badges de {usuario.Mention} en el `{challenge}`.",
            badges, actuales));
        if (elegidos is null) return;

        if (!await challengesRepository.SetBadgesUsuario(challenge, usuario.Id, [.. elegidos.Select(x => x.Id)]))
        {
            await ctx.ResponderErrorAsync($"{usuario.Mention} ya no tiene completado el challenge `{challenge}`: no se modificaron sus badges.");
            return;
        }

        DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Badges actualizados")
                .WithDescription(
                    $"Se corrigieron los badges de {usuario.Mention} en el `{challenge}`.\n\n" +
                    $"**Antes:** {antes}\n**Ahora:** {ChallengeBadges.Etiquetas(badges, elegidos)}")
                .WithColor(DiscordColor.Green));

        foreach (ChallengeBadge badge in elegidos)
            builder.AddEmbed(EmbedBadge(badge));

        await ctx.EditResponseAsync(builder);
    }

    private static DiscordEmbedBuilder EmbedBadge(ChallengeBadge badge) =>
        new DiscordEmbedBuilder { Color = DiscordColor.Blurple, ImageUrl = badge.Url }
            .WithFooter(BadgesUsuario.CodigoAnilist(badge.Url));

    private sealed record EleccionBadges(
        string Titulo, string Instruccion, string Detalle, string SinEfecto, List<ChallengeBadge> Badges, List<ChallengeBadge> Actuales);

    /// <summary>
    /// Pide los badges obtenidos, partiendo de los actuales, y espera a que se confirmen; hasta entonces la
    /// selección se puede cambiar. Devuelve null si se cancela o se agota el tiempo, ya avisado a quien ejecutó
    /// el comando.
    /// </summary>
    private async Task<List<ChallengeBadge>?> ElegirBadgesAsync(SlashCommandContext ctx, EleccionBadges eleccion)
    {
        DateTimeOffset limite = ctx.Interaction.CreationTimestamp.Add(VidaEleccionBadges);
        List<ChallengeBadge> elegidos = eleccion.Actuales;

        while (true)
        {
            DiscordMessage mensaje = await ctx.EditResponseAsync(RenderEleccionBadges(eleccion, elegidos));

            TimeSpan restante = limite - DateTimeOffset.UtcNow;
            (ComponentInteractionCreatedEventArgs? componente, _) = restante <= TimeSpan.Zero
                ? (null, null)
                : await DiscordInteractivity.EsperarInteraccionAsync(interactivity, mensaje, ctx.User, null, haySelect: true,
                    restante < InactividadEleccionBadges ? restante : InactividadEleccionBadges);

            if (componente is null)
            {
                await ctx.ResponderErrorAsync($"Se agotó el tiempo para confirmar los badges. {eleccion.SinEfecto}");
                return null;
            }

            await componente.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            switch (componente.Id)
            {
                case SelectBadges:
                    elegidos = ChallengeBadges.Elegidos(eleccion.Badges, componente.Values);
                    break;
                case BotonConfirmarBadges when ChallengeBadges.PuedeConfirmarse(elegidos, eleccion.Actuales):
                    return elegidos;
                case BotonCancelarBadges:
                    await ctx.DeleteResponseAsync();
                    await ctx.FollowupAsync(new DiscordEmbedBuilder()
                        .WithTitle("Operación cancelada")
                        .WithDescription(eleccion.SinEfecto)
                        .WithColor(DiscordColor.Gray), ephemeral: true);
                    return null;
            }
        }
    }

    private static DiscordWebhookBuilder RenderEleccionBadges(EleccionBadges eleccion, List<ChallengeBadge> elegidos)
    {
        List<ChallengeBadge> badges = eleccion.Badges;

        DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle(eleccion.Titulo)
                .WithDescription(
                    $"{eleccion.Instruccion} Puedes cambiar la selección todas las veces que quieras antes de confirmar.\n\n" +
                    $"{eleccion.Detalle}\n**Seleccionados ({elegidos.Count}/{badges.Count}):** {ChallengeBadges.Etiquetas(badges, elegidos)}")
                .WithColor(DiscordColor.Blurple));

        for (int i = 0; i < badges.Count; i++)
        {
            bool elegido = elegidos.Contains(badges[i]);
            builder.AddEmbed(new DiscordEmbedBuilder()
                .WithTitle($"{(elegido ? "✅ " : string.Empty)}{ChallengeBadges.Etiqueta(i)}")
                .WithImageUrl(badges[i].Url)
                .WithColor(elegido ? DiscordColor.Green : DiscordColor.Gray));
        }

        return builder
            .AddActionRowComponent(new DiscordSelectComponent(SelectBadges, "Badges obtenidos",
                badges.Select((x, i) => new DiscordSelectComponentOption(
                    ChallengeBadges.Etiqueta(i), i.ToString(CultureInfo.InvariantCulture), isDefault: elegidos.Contains(x))),
                minOptions: 1, maxOptions: badges.Count))
            .AddActionRowComponent(
                new DiscordButtonComponent(DiscordButtonStyle.Success, BotonConfirmarBadges, "Confirmar",
                    !ChallengeBadges.PuedeConfirmarse(elegidos, eleccion.Actuales)),
                new DiscordButtonComponent(DiscordButtonStyle.Danger, BotonCancelarBadges, "Cancelar"));
    }

    private const string SelectBadges = $"{ChallengeEditorPanel.PrefijoComponentes}badges";
    private const string BotonConfirmarBadges = $"{ChallengeEditorPanel.PrefijoComponentes}badges-confirmar";
    private const string BotonCancelarBadges = $"{ChallengeEditorPanel.PrefijoComponentes}badges-cancelar";

    private static readonly TimeSpan InactividadEleccionBadges = TimeSpan.FromMinutes(3);

    // El token de la interacción vence a los 15 minutos; se corta antes para alcanzar a registrar o avisar.
    private static readonly TimeSpan VidaEleccionBadges = TimeSpan.FromMinutes(14);

    private const int UsuariosPorPagina = 8;

    private const int MaxImagenesPorGaleria = 10;
}
