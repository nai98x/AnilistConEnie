using System.Globalization;
using AnilistConEnie.Application.Anilist;
using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

public class ChallengesUsuarioService(
    BotConfiguration config,
    AnilistService anilistService,
    DiscordLogService logService,
    IChallengesRepository challengesRepository,
    IUsuariosRepository usuariosRepository)
{
    // Discord admite hasta 4000 caracteres de texto por mensaje con Components V2; se deja margen para el
    // encabezado y las marcas del bloque de código.
    private const int CaracteresCodigoPorPagina = 3500;

    private const int ItemsPorPagina = 8;

    public async Task ResponderAsync(SlashCommandContext ctx, DiscordMember usuario, bool efimero)
    {
        await ctx.DeferResponseAsync(efimero);

        try
        {
            UsuarioAnilist? userAnilist = await usuariosRepository.GetPerfil(usuario.Id);
            if (userAnilist is null || !AnilistProfileUrl.TryGetUserId(userAnilist.AnilistURL, out int anilistUserId))
            {
                await ctx.ResponderErrorAsync($"{usuario.Mention} no tiene un AniList vinculado");
                return;
            }

            DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

            List<UsuarioChallenge> challengesUsuario = await challengesRepository.GetChallengesUsuario(usuario.Id);
            List<Challenge> todos = await challengesRepository.GetLista();
            List<Challenge> noCompletados = ChallengeProgreso.NoCompletados(todos, challengesUsuario);

            List<Challenge> enCurso = [];
            bool anilistDisponible = true;
            try
            {
                enCurso = await anilistService.ChallengesPostsFromMemberAsync(anilistUserId, noCompletados);
            }
            catch (AnilistNoDisponibleException)
            {
                anilistDisponible = false;
            }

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
                c => !anilistDisponible ? string.Empty
                    : conPost.Contains(c.Nombre) ? "Post realizado" : "Post no creado");

            List<GrupoBadges> gruposBadges = BadgesUsuario.PorCategoria(badgesUsuario, categorias);
            SelectorTab? selectorTamanio = gruposBadges.Count == 0 ? null : new SelectorTab(
                "Tamaño de los badges",
                [.. BadgesUsuario.Anchos.Select(ancho => new OpcionTab(
                    $"img{ancho}",
                    [.. BadgesUsuario.PaginasCodigo(gruposBadges, CaracteresCodigoPorPagina, ancho)
                        .Select(p => new DiscordTextDisplayComponent($"```\n{p}\n```"))],
                    ancho == BadgesUsuario.AnchoPredeterminado))]);

            DiscordColor color = DiscordEmojiHelper.GetColor();

            await DiscordInteractivity.SwitchTabsContainerV2Async(ctx,
            [
                new TabV2("completados", "Completados",
                    $"{titulo}\n**Completados** · {challengesUsuario.Count.ToSpanish()} · Total de XP obtenida: **{xpTotal.ToSpanish()}** {umaPoints}",
                    completados, "(Ningún challenge completado)", color),
                new TabV2("en-curso", "En curso", $"{titulo}\n**En curso** · post publicado, falta completarlo",
                    Items(enCurso.Where(c => c.Disponible), Vencimiento),
                    anilistDisponible ? "(Ningún challenge en curso)" : AnilistErrorEmbed.Descripcion, color),
                new TabV2("no-inscritos", "No inscritos", $"{titulo}\n**No inscritos** · disponibles sin post publicado",
                    Items(anilistDisponible ? sinPostDisponibles : [], Vencimiento),
                    anilistDisponible ? "(Ningún challenge pendiente de hacer el post)" : AnilistErrorEmbed.Descripcion, color),
                new TabV2("no-disponibles", "No disponibles", $"{titulo}\n**No disponibles** · ya cerrados",
                    noDisponibles, "(Ningún challenge no disponible)", DiscordColor.Red),
                new TabV2("badges", "Badges AniList",
                    $"{titulo}\n**Badges para AniList** · {badgesUsuario.Count.ToSpanish()} badge(s). Elige el tamaño, copia el bloque y pégalo en tu perfil" +
                    (selectorTamanio?.Opciones.Any(o => o.Paginas.Count > 1) == true ? "; si hay varias páginas, pégalas todas en orden, una debajo de otra, porque juntas forman un solo bloque." : "."),
                    [], "(Ningún badge asignado)", color, Selector: selectorTamanio)
            ], porPagina: ItemsPorPagina);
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
}
