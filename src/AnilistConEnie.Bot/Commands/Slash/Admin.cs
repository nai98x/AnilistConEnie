using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using AnilistConEnie.Application.Anilist;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Commands.Framework.AutoComplete;
using AnilistConEnie.Bot.Commands.Framework.Checks;
using AnilistConEnie.Bot.Commands.Framework.Choices;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Entities.Anilist;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Interactivity;
using Microsoft.Extensions.DependencyInjection;
using AnilistConEnie.Bot.Extensions;
using DSharpPlus.Exceptions;

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("admin")]
[Description("Comandos de los admins del servidor")]
[RequireKamiSama]
//[TestCommand]
public class Admin(
    BotConfiguration config,
    CooldownsSettings cooldownsSettings,
    LimpiezaMiembrosSettings limpiezaSettings,
    ImagenesSettings imagenes,
    EnlacesSettings enlaces,
    DiscordBotService discordBotService,
    DiscordLogService logService,
    EmoteModeState emoteModeState,
    AnilistService anilistService,
    GuildMaintenanceService guildMaintenanceService,
    InviteLinkState inviteLinkState,
    IAnilistClient anilistClient,
    IUsuariosRepository usuariosRepository,
    IAnilistBaneadosRepository anilistBaneadosRepository,
    IXpUsuariosRepository xpUsuariosRepository,
    IHttpClientFactory httpClientFactory,
    InteractivityExtension interactivity)
{
    // Límite de subida de Discord para bots.
    private const long MaxAdjuntoBytes = 10 * 1024 * 1024;


    [Command("kick_no_verificados")]
    [Description("Expulsa del servidor a los miembros no verificados")]
    public async Task KickNoVerificados(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        DiscordRole noVerificadoRole = ctx.Guild!.Roles[config.Roles.NoVinculado];
        List<DiscordMember> miembrosNoVerificados = ctx.Guild.Members.Values.Where(x => x.Roles.Contains(noVerificadoRole)).ToList();

        if (miembrosNoVerificados.Count == 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent("No hay miembros sin verificar."));
            return;
        }

        const int maxListados = 30;
        string listado = string.Join("\n", miembrosNoVerificados.Take(maxListados).Select(x => $"- {x.DisplayName} ({x.Mention})"));
        if (miembrosNoVerificados.Count > maxListados)
            listado += $"\n- … y {miembrosNoVerificados.Count - maxListados} más";

        bool confirmado = await DiscordInteractivity.GetSiNoInteractivity(
            ctx, $"¿Expulsar a los miembros no verificados? ({miembrosNoVerificados.Count})", listado, borrarMensaje: true);

        if (!confirmado)
        {
            await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().WithContent("Expulsión cancelada: no se expulsó a nadie.").AsEphemeral());
            return;
        }

        int kickeados = 0, fallidos = 0;
        foreach (DiscordMember pendiente in miembrosNoVerificados)
        {
            // Pudo vincularse o irse mientras se esperaba la confirmación.
            if (!ctx.Guild.Members.TryGetValue(pendiente.Id, out DiscordMember? memberToKick) || !memberToKick.Roles.Contains(noVerificadoRole))
                continue;

            try
            {
                await memberToKick.RemoveAsync("AUTO KICK POR NO VINCULAR ANILIST");
                kickeados++;
            }
            catch (Exception ex)
            {
                fallidos++;
                await logService.LogException(ctx.Guild, ex, $"Kick no verificados ({memberToKick.Id})");
            }
        }

        string resultado = $"Miembros expulsados por no verificarse: {kickeados}";
        if (fallidos > 0) resultado += $"\nNo se pudo expulsar a {fallidos}.";
        await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().WithContent(resultado).AsEphemeral());
    }

    [Command("permitir_invite")]
    [Description("Permite que el miembro pase links de invitacion")]
    public async Task PermitirInvite(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("Miembro para habilitar invites")] DiscordUser user)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        DiscordMember member;
        try
        {
            member = await ctx.Guild!.GetMemberAsync(user.Id);
        }
        catch (NotFoundException)
        {
            await ctx.ResponderErrorAsync($"{user.Mention} no se encuentra en el servidor");
            return;
        }

        DiscordRole role = ctx.Guild.Roles[config.Roles.Invite];

        if (member.Roles.All(y => y.Id != role.Id))
        {
            await member.GrantRoleAsync(role);
            inviteLinkState.AddLinkRoleUser(member.Id, RelojServidor.Ahora.AddMinutes(cooldownsSettings.InvitePermisoMinutos));

            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Invitaciones permitidas",
                Description = $"{member.Mention}, puedes mandar invitaciones a otros servidores por los próximos {cooldownsSettings.InvitePermisoMinutos} minutos.",
                Color = DiscordColor.Green
            }).AddMention(new UserMention(member.Id)));
        }
        else
        {
            await ctx.ResponderErrorAsync($"{member.Mention} ya tiene permiso para mandar invitaciones a otros servidores.");
        }
    }

    [Command("emotemode_enable")]
    [Description("Activa el emote mode (Staff)")]
    public async Task EmoteModeEnable(
        SlashCommandContext ctx,
        [Parameter("Emote")] [Description("El emote que quieres utilizar")] string emojiStr)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        DiscordEmoji? emote = DiscordEmojiHelper.ToEmoji(ctx.Client, emojiStr);
        if (emote is null)
        {
            await ctx.ResponderErrorAsync("Debes pasar un emoji");
            return;
        }

        string name = emote.Name + "mode";
        if (!emoteModeState.YepMode)
        {
            emoteModeState.ActivarYepMode(emote);

            DiscordEmbedBuilder embed = new() { Title = $"{name} activado" };
            if (emote.Id != 0) embed.WithImageUrl(emote.Url);

            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(embed));
        }
        else
        {
            emoteModeState.ActivarYepMode(emote);
            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Emote cambiado",
                Description = $"El {name} ahora tiene asignado otro emote"
            }));
        }
    }

    [Command("emotemode_disable")]
    [Description("Desactiva el emote mode (Staff)")]
    public async Task EmoteModeDisable(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        if (emoteModeState is { YepMode: true, Emote: not null })
        {
            string name = emoteModeState.Emote.Name + "mode";
            emoteModeState.DesactivarYepMode();

            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(new DiscordEmbedBuilder { Title = $"{name} desactivado" }));
        }
        else
        {
            await ctx.ResponderErrorAsync("El emote mode no estaba activado");
        }
    }

    [Command("anilist_desvinculados")]
    [Description("Muestra los perfiles que no tienen cuenta de AniList vinculada")]
    public async Task Desvinculados(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<UsuarioAnilist> vinculadosBd = await usuariosRepository.GetVinculados();

        List<DiscordMember> vinculados = ctx.Guild!.Members.Values
            .Where(member => vinculadosBd.Any(x => (ulong)x.UserId == member.Id))
            .ToList();

        List<DiscordMember> noVinculados = ctx.Guild.Members.Values.Except(vinculados).ToList();
        List<DiscordMember> noVinculadosNoBot = noVinculados.Where(x => !x.IsBot).ToList();

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            noVinculadosNoBot,
            porPagina: 10,
            header: $"## Usuarios sin cuenta vinculada de AniList\n-# Total: {noVinculadosNoBot.Count}",
            renderItem: member => new DiscordSectionComponent(
                text: $"### {member.DisplayName}\n{member.Mention}",
                accessory: new DiscordThumbnailComponent(member.AvatarUrlPreferido())),
            color: DiscordColor.Red);
    }

    [Command("multicuentas")]
    [Description("Lista los perfiles de AniList vinculados a más de un Discord")]
    public async Task Multicuentas(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        IReadOnlyList<GrupoMulticuenta> grupos = AnilistMulticuentas.Detectar(await usuariosRepository.GetVinculados());

        if (grupos.Count == 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Multicuentas",
                Description = "No hay perfiles de AniList vinculados a más de un Discord.",
                Color = DiscordColor.Green
            }));
            return;
        }

        Dictionary<long, long> xpPorUsuario = (await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!))
            .ToDictionary(x => x.UserId, x => x.Total);

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            grupos,
            porPagina: 5,
            header: $"## Perfiles de AniList con más de un Discord vinculado\n-# Total de perfiles con multicuenta: {grupos.Count}",
            renderItem: grupo =>
            {
                string miembros = string.Join("\n", grupo.DiscordIds.Select(id =>
                {
                    string nombre = ctx.Guild!.Members.TryGetValue((ulong)id, out DiscordMember? member) ? member.DisplayName : "ausente";
                    return $"- {Formatter.InlineCode(nombre)} (<@{id}>)";
                }));
                string texto = $"### {Formatter.MaskedUrl($"AniList #{grupo.AnilistId}", new Uri($"https://anilist.co/user/{grupo.AnilistId}"))} — {grupo.DiscordIds.Count} cuentas\n{miembros}";

                DiscordMember? principal = grupo.DiscordIds
                    .Select(id => ctx.Guild!.Members.GetValueOrDefault((ulong)id))
                    .OfType<DiscordMember>()
                    .MaxBy(m => xpPorUsuario.GetValueOrDefault((long)m.Id));

                return principal is null
                    ? new DiscordTextDisplayComponent(texto)
                    : new DiscordSectionComponent(texto, new DiscordThumbnailComponent(principal.AvatarUrlPreferido()));
            },
            color: DiscordColor.Orange,
            separarItems: true);
    }

    [Command("repartir_xp")]
    [Description("Administra la experiencia de los usuarios")]
    public async Task Xp(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        const string campoUsuarios = "usuarios";
        const string campoAccion = "accion";
        const string campoXp = "xp";
        const string campoCategoria = "categoria";
        string modalId = $"modal-{ctx.Interaction.Id}";
        TipoXp[] categorias = [TipoXp.Intercambios, TipoXp.Eventos, TipoXp.Challenges, TipoXp.Otros];

        DiscordModalBuilder modal = new DiscordModalBuilder()
            .WithCustomId(modalId)
            .WithTitle("Repartir xp")
            .AddRadioGroup(new DiscordRadioGroupComponent(campoAccion,
                Enum.GetValues<AccionXp>().Select(x => new DiscordRadioGroupOption(x.ToString(), ((Enum)x).GetDescription())).ToList(), true), "Acción")
            .AddTextInput(new DiscordTextInputComponent(campoXp, "500", null, true, DiscordTextInputStyle.Short, 1, 10), "Xp", "Xp a agregar o quitar a cada usuario")
            .AddRadioGroup(new DiscordRadioGroupComponent(campoCategoria,
                categorias.Select(x => new DiscordRadioGroupOption(x.ToString(), ((Enum)x).GetDescription())).ToList(), true), "Categoría", "Categoría a la que pertenece la xp")
            .AddSelectMenu(new DiscordUserSelectComponent(campoUsuarios, "Elige a los usuarios", false, 1, 25, true), "Usuarios", "Los usuarios a agregar o quitar xp");

        await ctx.Interaction.CreateResponseAsync(DiscordInteractionResponseType.Modal, modal);

        InteractivityResult<ModalSubmittedEventArgs> respuesta = await interactivity.WaitForModalAsync(modalId, ctx.User, TimeSpan.FromMinutes(5)).EsperandoUsuario();

        if (respuesta.TimedOut) return;

        DiscordInteraction interaccion = respuesta.Result.Interaction;
        await interaccion.DeferAsync(true);

        IReadOnlyDictionary<string, IModalSubmission> valores = respuesta.Result.Values;
        AccionXp accion = Enum.Parse<AccionXp>(((RadioGroupModalSubmission)valores[campoAccion]).Value!);
        TipoXp categoria = Enum.Parse<TipoXp>(((RadioGroupModalSubmission)valores[campoCategoria]).Value!);

        DiscordChannel channel = ctx.Guild!.Channels[config.Channels.ConfigBots];

        List<DiscordMember> members = [];
        foreach (ulong id in ((UserSelectMenuModalSubmission)valores[campoUsuarios]).Ids)
        {
            if (ctx.Guild.Members.TryGetValue(id, out DiscordMember? member) && !member.IsBot)
                members.Add(member);
        }

        if (members.Count == 0)
        {
            await interaccion.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("Ninguno de los usuarios elegidos es un miembro válido del servidor.")));
            return;
        }

        if (!int.TryParse(((TextInputModalSubmission)valores[campoXp]).Value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int xp) || xp == 0)
        {
            await interaccion.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("La xp debe ser un número entero mayor a cero, sin puntos ni comas. Para quitar xp usa la acción Quitar.")));
            return;
        }

        string accionStr = ((Enum)accion).GetDescription();
        string signo = accion == AccionXp.Agregar ? "+" : "-";
        string detalle = categoria switch
        {
            TipoXp.Eventos => $"### {signo} {xp} Xp\nPor haber participado en un evento o actividad.",
            TipoXp.Intercambios => $"### {signo} {xp} Xp\nPor haber participado en un intercambio.",
            TipoXp.Challenges => $"### {signo} {xp} Xp\nPor haber hecho un challenge.\n\n## Esta acción se hace automáticamente cuando se completa el challenge.",
            _ => $"### {signo} {xp} Xp\nPor haber algo que no es ni un evento, ni un intercambio, ni un challenge."
        };
        XpOperation operation = accion == AccionXp.Agregar ? XpOperation.Add : XpOperation.Remove;

        string confirmacion = $"{string.Join("\n", members.Select(x => $"- {x.Mention}"))}\n{detalle}";

        bool confirmed = await DiscordInteractivity.GetSiNoInteractivity(interactivity, interaccion, $"¿{accionStr} xp?", confirmacion);

        List<DiscordMember> aplicados = [], fallidos = [];

        if (confirmed)
        {
            foreach (DiscordMember miembro in members)
            {
                try
                {
                    int eventos = 0, intercambios = 0, challenges = 0, otros = 0;
                    switch (categoria)
                    {
                        case TipoXp.Eventos: eventos = xp; break;
                        case TipoXp.Intercambios: intercambios = xp; break;
                        case TipoXp.Challenges: challenges = xp; break;
                        default: otros = xp; break;
                    }

                    UserXp actual = await xpUsuariosRepository.AddRemove(miembro.Id, new UserXpDelta { Total = xp, Challenges = challenges, Eventos = eventos, Intercambios = intercambios, Otros = otros }, operation);
                    aplicados.Add(miembro);
                    Telemetria.RegistrarXp(xp, OrigenXp.Admin, operation);

                    await channel.SendMessageAsync(new DiscordEmbedBuilder()
                        .WithTitle(accion == AccionXp.Agregar ? "Experiencia agregada" : "Experiencia quitada")
                        .WithColor(DiscordColor.Green)
                        .WithDescription($"## - {miembro.DisplayName} ({miembro.Mention})\n{detalle}")
                        .WithThumbnail(miembro.AvatarUrlPreferido()));

                    await logService.IntentarAsync(ctx.Guild, $"Admin xp - rango de {miembro.Id}",
                        () => guildMaintenanceService.SincronizarRango(ctx.Guild, miembro, actual.Total));
                }
                catch (Exception ex)
                {
                    await logService.LogException(ctx.Guild, ex, $"Admin xp - {miembro.Id}");

                    // La xp ya se modificó: lo que falló fue el anuncio en el canal.
                    if (aplicados.Contains(miembro)) continue;

                    fallidos.Add(miembro);

                    await channel.SendMessageAsync(new DiscordEmbedBuilder()
                        .WithTitle("Experiencia no agregada")
                        .WithColor(DiscordColor.Red)
                        .WithDescription($"Ocurrió un error modificando la experiencia de {miembro.DisplayName}."));
                }
            }
        }

        await interaccion.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddEmbed(ResultadoReparto(accion, xp, confirmed, aplicados, fallidos)));
    }

    private static DiscordEmbedBuilder ResultadoReparto(AccionXp accion, int xp, bool confirmado, List<DiscordMember> aplicados, List<DiscordMember> fallidos)
    {
        if (!confirmado)
        {
            return new DiscordEmbedBuilder()
                .WithTitle("Sin cambios")
                .WithDescription("No se modificó la xp de nadie: cancelaste o se agotó el tiempo para confirmar.")
                .WithColor(DiscordColor.Yellow);
        }

        static string Lista(List<DiscordMember> miembros) => string.Join("\n", miembros.Select(x => $"- {x.Mention}"));

        List<string> secciones = [];
        if (aplicados.Count > 0)
            secciones.Add($"{(accion == AccionXp.Agregar ? "Se agregaron" : "Se quitaron")} **{xp} de xp** a {aplicados.Count} usuario(s):\n{Lista(aplicados)}");
        if (fallidos.Count > 0)
            secciones.Add($"⚠️ No se pudo modificar la xp de {fallidos.Count} usuario(s):\n{Lista(fallidos)}");

        return new DiscordEmbedBuilder()
            .WithTitle("Reparto de xp terminado")
            .WithDescription(string.Join("\n\n", secciones))
            .WithColor(fallidos.Count > 0 ? DiscordColor.Orange : DiscordColor.Green);
    }

    [Command("transferir_xp")]
    [Description("Copia la xp de un usuario a otro, con todo su historial")]
    public async Task TransferirXp(
        SlashCommandContext ctx,
        [Parameter("Origen")] [Description("Usuario del que se copia la xp")] DiscordUser origen,
        [Parameter("Destino")] [Description("Usuario que recibe la xp")] DiscordUser destino,
        [Parameter("Modo")] [Description("Reemplazar la xp del destino por la del origen, o sumarla a la que ya tiene")] ModoTransferenciaXp modo = ModoTransferenciaXp.Reemplazar)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        if (ctx.Channel.Id != config.Channels.ConfigBots)
        {
            await ctx.ResponderErrorAsync($"Este comando solo se puede usar en {ctx.Guild!.Channels[config.Channels.ConfigBots].Mention}.");
            return;
        }

        if (origen.Id == destino.Id)
        {
            await ctx.ResponderErrorAsync("El origen y el destino son el mismo usuario.");
            return;
        }

        UsuarioAnilist? perfilOrigen = await usuariosRepository.GetPerfil(origen.Id);
        UsuarioAnilist? perfilDestino = await usuariosRepository.GetPerfil(destino.Id);

        if (!AnilistProfileUrl.TryGetUserId(perfilDestino?.AnilistURL, out int anilistDestino))
        {
            await ctx.ResponderErrorAsync($"{destino.Mention} no tiene una cuenta de AniList vinculada.");
            return;
        }

        if (AnilistProfileUrl.TryGetUserId(perfilOrigen?.AnilistURL, out int anilistOrigen) && anilistOrigen != anilistDestino)
        {
            await ctx.ResponderErrorAsync(
                $"Solo se puede transferir xp entre cuentas del mismo perfil de AniList.\n" +
                $"- {origen.Mention}: {Formatter.MaskedUrl($"AniList #{anilistOrigen}", new Uri($"https://anilist.co/user/{anilistOrigen}"))}\n" +
                $"- {destino.Mention}: {Formatter.MaskedUrl($"AniList #{anilistDestino}", new Uri($"https://anilist.co/user/{anilistDestino}"))}");
            return;
        }

        UserXp? xpOrigen = await xpUsuariosRepository.Obtener(origen.Id);
        if (xpOrigen is null)
        {
            await ctx.ResponderErrorAsync($"{origen.Mention} no tiene xp registrada.");
            return;
        }

        UserXp? xpDestino = await xpUsuariosRepository.Obtener(destino.Id);
        bool reemplazar = modo == ModoTransferenciaXp.Reemplazar;

        string detalle = reemplazar
            ? $"La xp y el historial de {destino.Mention} se **reemplazan** por los de {origen.Mention}."
            : $"La xp de {origen.Mention} se **suma** a la de {destino.Mention}, y los días que coinciden se suman en el historial.";

        string desc = $"- Origen: {origen.Mention} ({xpOrigen.Total} xp)\n" +
                      $"- Destino: {destino.Mention} ({xpDestino?.Total ?? 0} xp)\n\n" +
                      $"{detalle}\nLa xp de {origen.Mention} no se modifica.";

        bool confirmed = await DiscordInteractivity.GetSiNoInteractivity(ctx, "¿Transferir xp?", desc, borrarMensaje: true);

        if (!confirmed)
        {
            await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Transferencia cancelada")
                .WithColor(DiscordColor.Red)
                .WithDescription($"No se transfirió la xp de {origen.Mention} a {destino.Mention}.")));
            return;
        }

        UserXp resultado;
        try
        {
            resultado = await xpUsuariosRepository.Transferir(origen.Id, destino.Id, reemplazar);
        }
        catch (Exception ex)
        {
            await logService.LogException(ctx.Guild!, ex, $"Transferir xp de {origen.Id} a {destino.Id}");

            await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Experiencia no transferida")
                .WithColor(DiscordColor.Red)
                .WithDescription($"Ocurrió un error transfiriendo la experiencia de {origen.Mention} a {destino.Mention}.")));
            return;
        }

        await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Experiencia transferida")
            .WithColor(DiscordColor.Green)
            .WithDescription($"{desc}\n\n### {destino.Mention} queda con {resultado.Total} xp.")
            .WithThumbnail(destino.AvatarUrlPreferido(ctx.Guild))));
    }

    [Command("repartir_intercambio")]
    [Description("Reparte las personas asignadas a un intercambio")]
    public async Task RepartirIntercambio(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        const string placeholder = "Eli 1, Nai 1, Pepe 3, Gaby 2, etc";
        string modalId = $"modal-{ctx.Interaction.Id}";
        string customId = $"{ctx.User.Id}";

        DiscordModalBuilder modal = new DiscordModalBuilder()
            .WithCustomId(modalId)
            .WithTitle("Organizar intercambio")
            .AddTextInput(new DiscordTextInputComponent(customId, placeholder, null, true, DiscordTextInputStyle.Paragraph), "Opciones");

        await ctx.Interaction.CreateResponseAsync(DiscordInteractionResponseType.Modal, modal);

        InteractivityResult<ModalSubmittedEventArgs> modalInteraction = await interactivity.WaitForModalAsync(modalId, ctx.User, TimeSpan.FromMinutes(5)).EsperandoUsuario();

        if (modalInteraction.TimedOut) return;

        string value = modalInteraction.Result.Values[customId] is TextInputModalSubmission texto ? texto.Value : string.Empty;
        PedidosIntercambio pedidos = IntercambioHelper.ParsearPedidos(value);

        if (!pedidos.EsValido)
        {
            await modalInteraction.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.ChannelMessageWithSource,
                new DiscordInteractionResponseBuilder()
                    .AddEmbed(ErrorEmbed.De("Pedidos inválidos", string.Join("\n", pedidos.Errores)))
                    .AsEphemeral());
            return;
        }

        await modalInteraction.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

        Dictionary<string, int> pelisPorRecibir = pedidos.Pedidos.Shuffle();

        DiscordChannel canal = ctx.Guild!.Channels[config.Channels.Playroom];

        (List<string> reparto, Dictionary<string, int> detalle) = IntercambioHelper.Repartir(pelisPorRecibir);

        DiscordMessageBuilder builder = new DiscordMessageBuilder()
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Input")
                .WithDescription(value)
                .WithColor(DiscordColor.Yellow))
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Reparto para intercambio")
                .WithDescription(string.Join("\n", reparto))
                .WithColor(DiscordColor.Green))
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Detalle de usuarios que reparten")
                .WithDescription(string.Join("\n", detalle.Select(x => $"{x.Key} - {x.Value}")))
                .WithColor(DiscordColor.MidnightBlue));

        await canal.SendMessageAsync(builder);
    }

    [Command("pdd")]
    [Description("Postea la pregunta del dia")]
    public async Task Pdd(
        SlashCommandContext ctx,
        [Parameter("Titulo")] [Description("Titulo de la pregunta del dia")] string titulo,
        [Parameter("Source")] [Description("De que es el gif a mostrar")] string source,
        [Parameter("Link")] [Description("Link del gif a mostrar (o adjunta un archivo)")] string? link = null,
        [Parameter("Archivo")] [Description("Imagen o gif a mostrar (o pasa un link)")] DiscordAttachment? archivo = null)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        if (string.IsNullOrWhiteSpace(link) == archivo is null)
        {
            await ctx.ResponderErrorAsync("Debes pasar un link o adjuntar un archivo, uno solo de los dos.");
            return;
        }

        if (archivo is null && !UrlHelper.EsHttp(link))
        {
            await ctx.ResponderErrorAsync("El link de la imagen no es una URL válida (debe empezar con http:// o https://).");
            return;
        }

        if (archivo is not null && (archivo.MediaType?.StartsWith("image/", StringComparison.Ordinal) != true || archivo.FileSize > MaxAdjuntoBytes))
        {
            await ctx.ResponderErrorAsync($"El archivo debe ser una imagen o gif de hasta {MaxAdjuntoBytes / (1024 * 1024)} MB.");
            return;
        }

        await ctx.DeferResponseAsync(true);

        DiscordChannel channel = ctx.Guild!.Channels[config.Channels.Pdd];
        DiscordEmoji emote = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.GatoVanguard);
        DiscordRole rol = ctx.Guild.Roles[config.Roles.Pdd];

        DiscordEmbedBuilder embed = new DiscordEmbedBuilder()
            .WithThumbnail(imagenes.Pdd)
            .WithTitle(titulo)
            .WithDescription($"{Formatter.Italic($"---- gif: {source}")}\n¿Que pregunta quieres que se haga? {Formatter.MaskedUrl("Click acá", new Uri(enlaces.FormularioPdd))}")
            .WithImageUrl(archivo?.Url ?? link!.Trim())
            .WithFooter("Sugerir preguntas disminuye tu porcentaje de boludito", imagenes.Logo)
            .WithColor(DiscordColor.Blue);

        bool ok = await DiscordInteractivity.GetSiNoInteractivity(ctx, "Confirmar PDD", "Confirma la creación de esta pregunta del día", embed.Build());

        if (!ok)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("PDD no creada")
                .WithDescription("Se canceló la creación de la pregunta del día")
                .WithColor(DiscordColor.Red)));
            return;
        }

        DiscordMessageBuilder mensaje = new DiscordMessageBuilder()
            .WithContent($"Pregunta del dia {emote} {rol.Mention}")
            .WithAllowedMention(new RoleMention(rol.Id));

        if (archivo is not null)
        {
            // El adjunto del comando es temporal: se vuelve a subir con el mensaje para que no caduque.
            byte[] bytes = await httpClientFactory.CreateClient().GetByteArrayAsync(archivo.Url);
            string nombreArchivo = $"pdd{Path.GetExtension(archivo.FileName)}";
            embed.WithImageUrl($"attachment://{nombreArchivo}");
            mensaje.AddFile(nombreArchivo, bytes.ToMemoryStream());
        }

        DiscordMessage msg = await channel.SendMessageAsync(mensaje.AddEmbed(embed));

        string hoyString = RelojServidor.Hoy.ToString("yy MM dd");

        await channel.CreateThreadAsync(msg, hoyString, DiscordAutoArchiveDuration.Week);

        var threads = await ctx.Guild.ListActiveThreadsAsync();
        foreach (DiscordThreadChannel thread in threads.Threads)
        {
            if (thread.ParentId == config.Channels.Pdd && thread.Name.Trim() != hoyString && thread.ThreadMetadata?.IsArchived == false)
            {
                await thread.ModifyAsync(x =>
                {
                    x.IsArchived = true;
                    x.Locked = true;
                });
            }
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("PDD Creada con éxito")
            .WithDescription("Se creó la pdd y se archivaron los hilos de las pdd anteriores")
            .WithColor(DiscordColor.Green)));
    }

    [Command("listar_inactivos")]
    [Description("Lista los miembros inactivos hace meses y con poca experiencia; no expulsa a nadie")]
    public async Task ListarInactivos(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        HashSet<ulong> memberIds = ctx.Guild!.Members.Keys.ToHashSet();
        List<UsuarioActivo> inactivos = await usuariosRepository.GetUsuariosInactivos(memberIds, limpiezaSettings.InactividadMeses);
        Dictionary<ulong, UserXp> xpPorUsuario = await xpUsuariosRepository.ObtenerXpPorUsuario();
        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

        List<(DiscordMember Miembro, long Xp, DateTime UltimaActividad)> listado = [];
        foreach (UsuarioActivo inactivo in inactivos.OrderBy(x => x.LastActivity))
        {
            if (!ctx.Guild.Members.TryGetValue((ulong)inactivo.UserId, out DiscordMember? miembro) || miembro.IsBot) continue;

            long xp = xpPorUsuario.TryGetValue(miembro.Id, out UserXp? xpUsuario) ? xpUsuario.Total : 0;
            if (xp < limpiezaSettings.XpMinimoInactivo)
                listado.Add((miembro, xp, inactivo.LastActivity));
        }

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            listado,
            porPagina: 8,
            header: $"## Miembros inactivos\n" +
                    $"Sin actividad hace más de {limpiezaSettings.InactividadMeses} meses y con menos de {limpiezaSettings.XpMinimoInactivo.ToSpanish()} {umaPoints}\n" +
                    (listado.Count == 0 ? "-# (No hay ningún miembro que cumpla estas condiciones)" : $"-# Total: {listado.Count}"),
            renderItem: x => new DiscordSectionComponent(
                text: $"### {x.Miembro.DisplayName}\n{x.Miembro.Mention}\n" +
                      $"Última actividad: {x.UltimaActividad.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} · {x.Xp.ToSpanish()} {umaPoints}",
                accessory: new DiscordThumbnailComponent(x.Miembro.AvatarUrlPreferido())),
            color: DiscordColor.Orange);
    }

    [Command("anilist_banear")]
    [Description("Banea un perfil de AniList")]
    public async Task BanearAnilist(
        SlashCommandContext ctx,
        [Parameter("Username")] [Description("Nombre de usuario de AniList a banear")] string userName)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        if (!await EnsureCanalPermitidoAsync(ctx)) return;
        await ctx.DeferResponseAsync();

        AnilistUser? perfil;
        try
        {
            perfil = await anilistClient.SearchUserAsync(userName);
        }
        catch (AnilistNoDisponibleException)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(AnilistErrorEmbed.NoDisponible()));
            return;
        }

        if (perfil is null)
        {
            await ctx.ResponderErrorAsync("No se encontró el perfil de AniList con ese nombre de usuario.");
            return;
        }

        await anilistBaneadosRepository.Upsert(perfil.Id);

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Perfil baneado",
            Description = $"El perfil de AniList con el nombre de usuario `{userName}` ha sido baneado correctamente.",
            Color = DiscordColor.Green
        }));
    }

    [Command("anilist_desbanear")]
    [Description("Desbanea un perfil de AniList")]
    public async Task DesbanearAnilist(
        SlashCommandContext ctx,
        [Parameter("Perfil")] [Description("Nombre de usuario de AniList, o su id elegido de la lista")] [SlashAutoCompleteProvider<AnilistBaneadosAutoCompleteProvider>] string perfil)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        if (!await EnsureCanalPermitidoAsync(ctx)) return;
        await ctx.DeferResponseAsync();

        perfil = perfil.Trim();
        List<UsuarioAnilistBaneado> baneados = await anilistBaneadosRepository.GetLista();
        UsuarioAnilistBaneado? baneado =
            int.TryParse(perfil, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? baneados.Find(x => x.AnilistUserId == id) : null;

        if (baneado is null)
        {
            AnilistUser? encontrado;
            try
            {
                encontrado = await anilistClient.SearchUserAsync(AnilistProfileUrl.ExtractUserName(perfil));
            }
            catch (AnilistNoDisponibleException)
            {
                await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(AnilistErrorEmbed.NoDisponible()));
                return;
            }

            baneado = baneados.Find(x => x.AnilistUserId == encontrado?.Id);
        }

        if (baneado is null)
        {
            await ctx.ResponderErrorAsync($"No hay ningún perfil baneado que coincida con `{perfil}`.");
            return;
        }

        await anilistBaneadosRepository.Delete(baneado.AnilistUserId);

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Perfil desbaneado",
            Description = $"El perfil de AniList {EnlaceBaneado(baneado)} ha sido desbaneado correctamente.",
            Color = DiscordColor.Green
        }));
    }

    private static string EnlaceBaneado(UsuarioAnilistBaneado baneado) =>
        Formatter.MaskedUrl($"AniList #{baneado.AnilistUserId}", new Uri($"https://anilist.co/user/{baneado.AnilistUserId}"));

    [Command("anilist_baneados")]
    [Description("Lista de perfiles baneados de AniList")]
    public async Task BaneadosAnilist(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        if (!await EnsureCanalPermitidoAsync(ctx)) return;
        await ctx.DeferResponseAsync();

        List<UsuarioAnilistBaneado> baneados = await anilistBaneadosRepository.GetLista();

        if (baneados.Count == 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Perfiles baneados",
                Description = "No hay perfiles de AniList baneados.",
                Color = DiscordColor.Green
            }));
            return;
        }

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            baneados.OrderBy(x => x.AnilistUserId).ToList(),
            porPagina: 30,
            header: $"## Perfiles de AniList baneados\n-# Total: {baneados.Count}",
            renderItem: x => new DiscordTextDisplayComponent($"- {EnlaceBaneado(x)}"),
            color: DiscordColor.Red);
    }

    [Command("rol_reaccion")]
    [Description("Agrega un rol a los que hayas reaccionado a un mensaje con un emoji")]
    public async Task RolReaccion(
        SlashCommandContext ctx,
        [Parameter("Rol")] [Description("Rol a asignar")] DiscordRole rol,
        [Parameter("Emoji")] [Description("Emoji de reaccion para obtener el rol")] string emoji,
        [Parameter("Mensaje")] [Description("Link del mensaje de anuncio (clic derecho > Copiar enlace del mensaje)")] string link)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        DiscordGuild guild = ctx.Guild!;
        if (!MensajeDiscordUrl.TryParse(link, out ulong guildId, out ulong canalId, out ulong mensajeId) || guildId != guild.Id)
        {
            await ctx.ResponderErrorAsync("El link del mensaje no es válido o es de otro servidor.");
            return;
        }

        await ctx.DeferResponseAsync();

        try
        {
            DiscordChannel canal = await guild.GetChannelAsync(canalId);
            DiscordMessage msgAnuncio = await canal.GetMessageAsync(mensajeId, skipCache: true);

            DiscordEmoji? emote = BuscarReaccion(msgAnuncio, emoji);
            if (emote is null)
            {
                await ctx.ResponderErrorAsync("El mensaje no tiene reacciones con ese emoji.");
                return;
            }

            List<DiscordMember> rolAgregado = [];
            int yaLoTenian = 0, fallidos = 0;
            await foreach (DiscordUser reaccionante in msgAnuncio.GetReactionsAsync(emote))
            {
                if (!guild.Members.TryGetValue(reaccionante.Id, out DiscordMember? member)) continue;
                if (member.Roles.Any(y => y.Id == rol.Id))
                {
                    yaLoTenian++;
                    continue;
                }

                try
                {
                    await member.GrantRoleAsync(rol);
                    rolAgregado.Add(member);
                }
                catch (Exception ex)
                {
                    fallidos++;
                    await logService.LogException(guild, ex, "Asignar rol por reacción");
                }
            }

            const int maxListados = 40;
            string desc = rolAgregado.Count == 0
                ? $"No se agregó el rol {rol.Mention} a nadie."
                : $"Se agregó el rol {rol.Mention} a {rolAgregado.Count} usuario(s):\n\n" +
                  string.Join("\n", rolAgregado.Take(maxListados).Select(x => $"- {x.DisplayName} ({x.Mention})"));
            if (rolAgregado.Count > maxListados) desc += $"\n- … y {rolAgregado.Count - maxListados} más";
            if (yaLoTenian > 0) desc += $"\n\nYa tenían el rol: {yaLoTenian}";
            if (fallidos > 0) desc += $"\n\n⚠️ No se pudo asignar a {fallidos}. Verifica que el rol del bot esté por encima.";

            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle(rolAgregado.Count == 0 ? "Sin cambios" : "Roles agregados")
                .WithColor(rolAgregado.Count == 0 || fallidos > 0 ? DiscordColor.Yellow : DiscordColor.Green)
                .WithDescription(desc)));
        }
        catch (Exception ex)
        {
            await logService.LogException(guild, ex, "Rol por reacción");
            await ctx.ResponderErrorAsync("No se pudo asignar el rol. Verifica que el mensaje exista y que el bot pueda ver el canal.");
        }
    }

    private static DiscordEmoji? BuscarReaccion(DiscordMessage mensaje, string texto)
    {
        // El selector de variante (U+FE0F) aparece o no según el cliente que escribió el emoji.
        static string Normalizar(string s) => s.Trim().Replace("\uFE0F", string.Empty);

        IEnumerable<DiscordEmoji> reacciones = mensaje.Reactions.Select(x => x.Emoji);

        Match custom = Regex.Match(texto.Trim(), @"^<a?:.+?:([0-9]+)>$");
        return custom.Success && ulong.TryParse(custom.Groups[1].Value, out ulong id)
            ? reacciones.FirstOrDefault(x => x.Id == id)
            : reacciones.FirstOrDefault(x => x.Id == 0 && Normalizar(x.Name) == Normalizar(texto));
    }

    [Command("anilist_vincular_force")]
    [Description("Registra un AniList en el servidor para otro usuario")]
    public async Task SetAnilistMod(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("Usuario de Discord para asignarle el AniList")] DiscordUser user,
        [Parameter("Perfil")] [Description("URL o nombre de usuario del perfil de AniList")] string perfil)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        string nombre = AnilistProfileUrl.ExtractUserName(perfil);

        AnilistUser? anilistUser;
        try
        {
            anilistUser = await anilistClient.SearchUserAsync(nombre);
        }
        catch (AnilistNoDisponibleException)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(AnilistErrorEmbed.NoDisponible()));
            return;
        }

        if (anilistUser is null)
        {
            await ctx.ResponderErrorAsync($"No se encontró el usuario de AniList `{nombre}`");
            return;
        }

        DiscordMember miembro;
        try
        {
            miembro = await ctx.Guild!.GetMemberAsync(user.Id);
        }
        catch (NotFoundException)
        {
            await ctx.ResponderErrorAsync($"{user.Mention} no se encuentra en el servidor");
            return;
        }

        string enlace = Formatter.MaskedUrl(anilistUser.Name, new Uri(anilistUser.SiteUrl));
        string detalle = $"Se va a vincular a {miembro.Mention} con el perfil {enlace}.";

        List<UsuarioAnilist> vinculados = await usuariosRepository.GetVinculados();
        UsuarioAnilist? actual = vinculados.Find(x => (ulong)x.UserId == miembro.Id);
        if (actual is not null)
            detalle += $"\n- Reemplaza a su {Formatter.MaskedUrl("perfil actual", new Uri(actual.AnilistURL))}.";

        List<UsuarioAnilist> otros = vinculados.FindAll(x => x.AnilistURL == anilistUser.SiteUrl && (ulong)x.UserId != miembro.Id);
        if (otros.Count > 0)
            detalle += $"\n- ⚠️ Ese perfil ya está vinculado a {string.Join(", ", otros.Select(x => $"<@{x.UserId}>"))}.";

        DiscordEmbedBuilder perfilEmbed = new DiscordEmbedBuilder()
            .WithTitle(anilistUser.Name)
            .WithUrl(anilistUser.SiteUrl)
            .WithColor(DiscordEmojiHelper.GetColor());
        if (!string.IsNullOrEmpty(anilistUser.AvatarMedium)) perfilEmbed.WithThumbnail(anilistUser.AvatarMedium);
        if (!string.IsNullOrEmpty(anilistUser.BannerImage)) perfilEmbed.WithImageUrl(anilistUser.BannerImage);

        bool confirmado = await DiscordInteractivity.GetSiNoInteractivity(
            ctx, "¿Vincular este perfil?", detalle, perfilEmbed.Build(), borrarMensaje: true);

        if (!confirmado)
        {
            await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Vinculación cancelada")
                .WithDescription($"No se modificó el AniList de {miembro.Mention}: cancelaste o se agotó el tiempo para confirmar.")
                .WithColor(DiscordColor.Yellow)));
            return;
        }

        await anilistService.TerminarVinculacion(ctx.Client, user, miembro, ctx.Guild!, anilistUser, true);

        await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Perfil guardado")
            .WithDescription($"Se vinculó a {miembro.Mention} con el perfil {enlace} correctamente.")
            .WithColor(DiscordColor.Green)));
    }

    private async Task<bool> EnsureCanalPermitidoAsync(SlashCommandContext ctx)
    {
        if (ctx.Channel.Id == config.Channels.Moderacion
            || ctx.Channel.Id == config.Channels.ConfigBots
            || ctx.Channel.Id == config.Channels.Playroom)
            return true;

        await ctx.ResponderErrorAsync("Este comando solo se puede usar en el canal de administración o en el canal de config bots.");
        return false;
    }

}
