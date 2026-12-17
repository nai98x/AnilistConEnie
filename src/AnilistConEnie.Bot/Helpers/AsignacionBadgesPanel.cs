using System.Globalization;
using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Exceptions;
using DSharpPlus.Interactivity;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>
/// Asignación manual de badges a quienes completaron un challenge sin badges registrados: se elige el
/// challenge y se recorre usuario por usuario, guardando cada elección en el momento.
/// </summary>
public class AsignacionBadgesPanel(IChallengesRepository challengesRepository, InteractivityExtension interactivity)
{
    private static readonly TimeSpan Inactividad = TimeSpan.FromMinutes(5);

    // El token de la interacción vence a los 15 minutos; se corta antes para alcanzar a cerrar el mensaje.
    private static readonly TimeSpan VidaPanel = TimeSpan.FromMinutes(14);

    private const int OpcionesPorSelect = 25;

    private const string SelectChallenge = $"{ChallengeEditorPanel.PrefijoComponentes}asignar-challenge";
    private const string SelectBadges = $"{ChallengeEditorPanel.PrefijoComponentes}asignar-badges";
    private const string BotonSaltear = $"{ChallengeEditorPanel.PrefijoComponentes}asignar-saltear";
    private const string BotonTerminar = $"{ChallengeEditorPanel.PrefijoComponentes}asignar-terminar";

    public async Task EjecutarAsync(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();
        DateTimeOffset limite = DateTimeOffset.UtcNow.Add(VidaPanel);

        List<ChallengeBadgesPendientes> challenges = await challengesRepository.GetChallengesConBadgesPendientes();
        if (challenges.Count == 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Asignar badges")
                .WithDescription("No hay usuarios pendientes: todos los que completaron un challenge con badges ya tienen sus badges registrados.")
                .WithColor(DiscordColor.Green)));
            return;
        }

        ChallengeBadgesPendientes? elegido = await ElegirChallengeAsync(ctx, challenges, limite);
        if (elegido is null) return;

        await AsignarAsync(ctx, elegido, limite);
    }

    private async Task<ChallengeBadgesPendientes?> ElegirChallengeAsync(SlashCommandContext ctx, List<ChallengeBadgesPendientes> challenges, DateTimeOffset limite)
    {
        List<ChallengeBadgesPendientes> opciones = [.. challenges.Take(OpcionesPorSelect)];
        string descripcion = "Elige el challenge al que asignarle badges. Solo aparecen los que tienen usuarios sin badges registrados.";
        if (challenges.Count > OpcionesPorSelect)
            descripcion += $"\n-# Se muestran los primeros {OpcionesPorSelect} de {challenges.Count}.";

        DiscordMessage mensaje = await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .AddEmbed(new DiscordEmbedBuilder().WithTitle("Asignar badges").WithDescription(descripcion).WithColor(DiscordColor.Blurple))
            .AddActionRowComponent(new DiscordSelectComponent(SelectChallenge, "Elige un challenge…",
                opciones.Select((c, i) => new DiscordSelectComponentOption(
                    Recortar(c.Nombre, 100), i.ToString(CultureInfo.InvariantCulture), $"{c.Badges} badge(s) · {c.Pendientes} usuario(s) pendiente(s)"))))
            .AddActionRowComponent(new DiscordButtonComponent(DiscordButtonStyle.Danger, BotonTerminar, "Cancelar")));

        (ComponentInteractionCreatedEventArgs? componente, _) =
            await DiscordInteractivity.EsperarInteraccionAsync(interactivity, mensaje, ctx.User, null, haySelect: true, Espera(limite));

        if (componente is not null)
            await componente.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

        if (componente?.Id == SelectChallenge
            && int.TryParse(componente.Values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out int indice)
            && indice < opciones.Count)
        {
            return opciones[indice];
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Asignar badges")
            .WithDescription(componente is null ? "Se agotó el tiempo para elegir el challenge." : "Cancelado.")
            .WithColor(DiscordColor.Gray)));
        return null;
    }

    private async Task AsignarAsync(SlashCommandContext ctx, ChallengeBadgesPendientes challenge, DateTimeOffset limite)
    {
        List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge.Nombre);
        List<UsuarioSinBadges> usuarios = await challengesRepository.GetUsuariosSinBadges(challenge.Nombre);

        int asignados = 0, salteados = 0;
        string? aviso = null;
        bool cortado = false;

        for (int i = 0; i < usuarios.Count; i++)
        {
            UsuarioSinBadges usuario = usuarios[i];
            DiscordWebhookBuilder builder = await RenderUsuarioAsync(ctx, challenge, badges, usuario, i, usuarios.Count, aviso);
            DiscordMessage mensaje = await ctx.EditResponseAsync(builder);

            (ComponentInteractionCreatedEventArgs? componente, _) =
                await DiscordInteractivity.EsperarInteraccionAsync(interactivity, mensaje, ctx.User, null, haySelect: true, Espera(limite));

            if (componente is null)
            {
                cortado = true;
                break;
            }

            await componente.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            if (componente.Id == BotonTerminar)
            {
                cortado = true;
                break;
            }

            if (componente.Id == BotonSaltear)
            {
                salteados++;
                aviso = $"⏭️ Se salteó a {Nombre(usuario, await ObtenerUsuarioAsync(ctx, usuario))}.";
                continue;
            }

            List<ChallengeBadge> elegidos = ChallengeBadges.Elegidos(badges, componente.Values);
            await challengesRepository.AsignarBadgesUsuario(challenge.Nombre, (ulong)usuario.UserId, [.. elegidos.Select(x => x.Id)]);
            asignados++;

            string etiquetas = string.Join(", ", elegidos.Select(x => ChallengeBadges.Etiqueta(badges.IndexOf(x))));
            aviso = $"✅ {Nombre(usuario, await ObtenerUsuarioAsync(ctx, usuario))}: {etiquetas}.";
        }

        int restantes = challenge.Pendientes - asignados;
        string resumen = $"**Asignados:** {asignados} usuario(s)\n**Salteados:** {salteados}\n**Siguen pendientes:** {restantes}";
        if (cortado) resumen = $"Se cortó antes de terminar (tiempo agotado o terminado a mano).\n\n{resumen}";
        if (restantes > 0) resumen += "\n\nVuelve a ejecutar el comando para continuar con los que quedan.";

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle($"Asignar badges · {challenge.Nombre}")
            .WithDescription(resumen)
            .WithColor(restantes == 0 ? DiscordColor.Green : DiscordColor.Orange)));
    }

    private static async Task<DiscordWebhookBuilder> RenderUsuarioAsync(
        SlashCommandContext ctx, ChallengeBadgesPendientes challenge, List<ChallengeBadge> badges, UsuarioSinBadges usuario,
        int indice, int total, string? aviso)
    {
        DiscordUser? discordUser = await ObtenerUsuarioAsync(ctx, usuario);
        bool enServidor = ctx.Guild!.Members.ContainsKey((ulong)usuario.UserId);

        string descripcion =
            $"**Usuario:** <@{usuario.UserId}> ({Nombre(usuario, discordUser)}){(enServidor ? string.Empty : " · ya no está en el servidor")}\n" +
            $"**AniList:** {(string.IsNullOrWhiteSpace(usuario.AnilistUrl) ? "(sin vincular)" : usuario.AnilistUrl)}\n" +
            $"**Post del challenge:** {challenge.Link}";
        if (usuario.Completados > 1) descripcion += $"\n**Lo completó:** {usuario.Completados} veces";
        descripcion += "\n\nElige los badges que obtuvo (puedes marcar varios).";

        DiscordEmbedBuilder encabezado = new DiscordEmbedBuilder()
            .WithTitle($"{challenge.Nombre} · usuario {indice + 1}/{total}")
            .WithDescription(descripcion)
            .WithColor(DiscordColor.Blurple);
        if (aviso is not null) encabezado.WithFooter(aviso);

        DiscordWebhookBuilder builder = new DiscordWebhookBuilder().AddEmbed(encabezado);

        for (int i = 0; i < badges.Count; i++)
            builder.AddEmbed(new DiscordEmbedBuilder().WithTitle(ChallengeBadges.Etiqueta(i)).WithImageUrl(badges[i].Url).WithColor(DiscordColor.Blurple));

        builder.AddActionRowComponent(new DiscordSelectComponent(SelectBadges, "Badges obtenidos…",
            badges.Select((_, i) => new DiscordSelectComponentOption(ChallengeBadges.Etiqueta(i), i.ToString(CultureInfo.InvariantCulture))),
            minOptions: 1, maxOptions: badges.Count));
        builder.AddActionRowComponent(
            new DiscordButtonComponent(DiscordButtonStyle.Secondary, BotonSaltear, "Saltear"),
            new DiscordButtonComponent(DiscordButtonStyle.Danger, BotonTerminar, "Terminar"));

        return builder;
    }

    private static async Task<DiscordUser?> ObtenerUsuarioAsync(SlashCommandContext ctx, UsuarioSinBadges usuario)
    {
        if (ctx.Guild!.Members.TryGetValue((ulong)usuario.UserId, out DiscordMember? miembro)) return miembro;

        try
        {
            return await ctx.Client.GetUserAsync((ulong)usuario.UserId);
        }
        catch (NotFoundException)
        {
            return null;
        }
    }

    private static string Nombre(UsuarioSinBadges usuario, DiscordUser? discordUser) =>
        discordUser switch
        {
            DiscordMember miembro => miembro.DisplayName,
            not null => discordUser.Username,
            _ => $"cuenta eliminada {usuario.UserId}"
        };

    private static TimeSpan Espera(DateTimeOffset limite)
    {
        TimeSpan restante = limite - DateTimeOffset.UtcNow;
        if (restante <= TimeSpan.Zero) return TimeSpan.FromMilliseconds(1);
        return restante < Inactividad ? restante : Inactividad;
    }

    private static string Recortar(string texto, int largo) => texto.Length <= largo ? texto : $"{texto[..(largo - 1)]}…";
}
