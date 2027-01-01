using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using AnilistConEnie.Application.Actividad;
using AnilistConEnie.Application.Grinch;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Bot.Commands.Framework.AutoComplete;
using AnilistConEnie.Bot.Commands.Framework.Checks;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Entities.Anilist;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.ArgumentModifiers;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using DSharpPlus.Exceptions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("owner")]
[RequireOwner]
public class Owner(XpState xpState, FechaEntradaState fechaEntradaState, GuildMaintenanceService guildMaintenanceService, GrinchService grinchService, StarboardService starboardService, DiscordBotService discordBotService, IAnilistClient anilistClient, IHostApplicationLifetime appLifetime, BotConfiguration config, IXpUsuariosRepository xpUsuariosRepository, IXpMultiplicadoresRepository xpMultiplicadoresRepository, IGrinchRepository grinchRepository, IUsuariosRepository usuariosRepository, IMensajesDiariosRepository mensajesDiariosRepository, INicknamesPermanentesRepository nicknamesPermanentesRepository, MensajesDiariosSettings mensajesDiariosSettings, XpSettings xpSettings, ImagenesSettings imagenes, ILogger<Owner> logger)
{
    private static readonly (string Variante, ulong CanalId, ulong MensajeId)[] MuestrasStarboard =
    [
        ("Texto + link de YouTube", 862408834693070901, 1462630050343026720)
    ];

    [Command("test")]
    [Description("Comando general para testear cosas")]
    public async Task TestCommand(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();
        await ctx.EditResponseAsync($"Variantes del starboard ({MuestrasStarboard.Length}):");

        for (int i = 0; i < MuestrasStarboard.Length; i++)
        {
            (string variante, ulong canalId, ulong mensajeId) = MuestrasStarboard[i];
            string titulo = $"-# {i + 1}. {variante}";
            try
            {
                DiscordMessageBuilder muestra = await starboardService.VistaPrevia(ctx.Client, ctx.Guild!, canalId, mensajeId);
                await ctx.FollowupAsync(new DiscordFollowupMessageBuilder(muestra.WithContent($"{titulo}\n{muestra.Content}")).AsEphemeral());
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Falló la muestra de starboard {Variante}", variante);
                await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().WithContent($"{titulo}\n❌ {ex.Message}").AsEphemeral());
            }
        }
    }

    private static int _poblandoStarboard;

    [Command("poblar_starboard")]
    [Description("Publica en el starboard el historial guardado en la base, del más viejo al más nuevo")]
    public async Task PoblarStarboard(SlashCommandContext ctx,
        [Parameter("Cantidad")] [Description("Cuántos mensajes publicar; si no se indica, todos los que falten")] [MinMaxValue(minValue: 1)] int? cantidad = null)
    {
        await ctx.DeferEphemeralAsync();

        // Lo que publicara el bot de pruebas no lo podría editar después el de producción.
        if (discordBotService.Debug)
        {
            await ctx.EditResponseAsync("❌ Este comando solo corre con el bot de producción.");
            return;
        }

        if (Interlocked.Exchange(ref _poblandoStarboard, 1) == 1)
        {
            await ctx.EditResponseAsync($"⏳ Ya se está poblando el starboard, el avance está en <#{config.Channels.LogChannelInfo}>.");
            return;
        }

        // En segundo plano: con todo el historial tarda mucho más que los 15 minutos que dura la interacción.
        _ = Task.Run(() => PoblarStarboardAsync(ctx.Client, ctx.Guild!, cantidad));
        await ctx.EditResponseAsync($"✅ Empezó. El avance se ve en <#{config.Channels.LogChannelInfo}>. Para cortarlo, `/owner reiniciar`: al volver a correrlo sigue donde quedó.");
    }

    private async Task PoblarStarboardAsync(DiscordClient client, DiscordGuild guild, int? cantidad)
    {
        const int mensajesPorAviso = 25;
        DiscordChannel canal = guild.Channels[config.Channels.LogChannelInfo];
        try
        {
            DiscordMessage aviso = await canal.SendMessageAsync("⭐ Poblando el starboard...");
            ResultadoPoblado resultado = await starboardService.Poblar(client, guild, cantidad, async (publicados, total) =>
            {
                if (publicados % mensajesPorAviso != 0) return;
                try
                {
                    await aviso.ModifyAsync($"⭐ Poblando el starboard: {publicados} de {total}");
                }
                catch (Exception ex) { logger.LogWarning(ex, "No se pudo actualizar el avance del starboard"); }
            });

            string resumen = $"⭐ Starboard: {resultado.Publicados} publicados, {resultado.Restantes} sin publicar.";
            if (resultado.Fallidos.Count > 0)
                resumen += $"\n❌ Fallaron {resultado.Fallidos.Count} (el detalle está en <#{config.Channels.LogChannelError}>):\n"
                    + string.Join('\n', resultado.Fallidos.Take(15).Select(x => $"- https://discord.com/channels/{guild.Id}/{x.CanalId}/{x.MensajeId}"));
            await canal.SendMessageAsync(resumen);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Se cortó el poblado del starboard");
            await canal.SendMessageAsync($"❌ Se cortó el poblado del starboard: {ex.Message}\nAl volver a correr el comando sigue donde quedó.");
        }
        finally { Interlocked.Exchange(ref _poblandoStarboard, 0); }
    }

    [Command("testv2")]
    [Description("Showcase de Components V2 (container, section, gallery, separator)")]
    public async Task TestComponentsV2(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        DiscordContainerComponent container = new(
            components:
            [
                new DiscordTextDisplayComponent(
                    "# Components V2\n" +
                    "Esto es un **container** con borde de color. Adentro van todos los demás " +
                    "componentes; el texto va en `TextDisplay`, ya no en `content` ni embeds."),

                new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Large),

                new DiscordSectionComponent(
                    text: "## Section con thumbnail\n" +
                          "Una *section* es texto a la izquierda y un **accessory** a la derecha " +
                          "(thumbnail o botón). Acá va una imagen.",
                    accessory: new DiscordThumbnailComponent(
                        imagenes.Logo,
                        description: "Logo")),

                new DiscordSeparatorComponent(divider: false, spacing: DiscordSeparatorSpacing.Small),

                new DiscordSectionComponent(
                    text: "## Section con botón\n" +
                          "El accessory también puede ser un botón interactivo.",
                    accessory: new DiscordButtonComponent(
                        DiscordButtonStyle.Primary, "owner-testv2-boton", "Tócame")),

                new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small),

                new DiscordTextDisplayComponent("## Media gallery"),
                new DiscordMediaGalleryComponent(
                [
                    new DiscordMediaGalleryItem(
                        imagenes.Logo,
                        description: "Imagen 1"),
                    new DiscordMediaGalleryItem(
                        imagenes.Logo,
                        description: "Imagen 2")
                ])
            ],
            color: DiscordEmojiHelper.GetColor());

        DiscordMessageBuilder builder = new DiscordMessageBuilder()
            .EnableV2Components()
            .AddContainerComponent(container)
            .AddActionRowComponent(
                new DiscordLinkButtonComponent("https://anilist.co", "Botón top-level (fuera del container)"));

        await ctx.EditResponseAsync(builder);
    }

    [Command("reiniciar")]
    [Description("Reinicia el bot")]
    public async Task Restart(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();
        await ctx.EditResponseAsync("Reiniciando el bot...");

        appLifetime.StopApplication();
    }

    [Command("test_db")]
    [Description("Prueba la conexión a la base de datos relacional")]
    public async Task TestDb(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        Stopwatch sw = Stopwatch.StartNew();
        try
        {
            UserXp? xp = await xpUsuariosRepository.Obtener(ctx.User.Id);
            sw.Stop();
            await ctx.EditResponseAsync(
                $"✅ Conexión OK ({sw.ElapsedMilliseconds} ms). Lectura de prueba: " +
                $"{(xp is null ? "sin registro propio (consulta ejecutada igual)" : $"total {xp.Total} XP")}.");
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogError(ex, "Falló el test de conexión a la base de datos");
            await ctx.EditResponseAsync($"❌ Falló la conexión ({sw.ElapsedMilliseconds} ms): {ex.Message}");
        }
    }

    [Command("debugxpenable")]
    [Description("Enable Debug de xp")]
    public async Task EnableDebugXp(SlashCommandContext ctx, [Parameter("Usuario")] [Description("El usuario del que quieres debuggear su xp")] DiscordUser usuario)
    {
        await ctx.DeferEphemeralAsync();
        
        xpState.EnableDebugXp(usuario.Id);

        await discordBotService.Playroom.SendMessageAsync($"Empezo el debug de xp del usuario {usuario.Username}");
        await ctx.DeleteResponseAsync();
    }

    [Command("debugxpdisable")]
    [Description("Disable Debug de xp")]
    public async Task DisableDebugXp(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        xpState.DisableDebugXp();

        await discordBotService.Playroom.SendMessageAsync("Finalizo el debug de xp");
        await ctx.DeleteResponseAsync();
    }
    
    [Command("permanent_username_set")]
    [Description("Set permanent username")]
    public async Task SetPermanentUsername(
        SlashCommandContext ctx, 
        [Parameter("Usuario")] [Description("El usuario del que quieres que tenga el nickname permanente")] DiscordMember member,
        [Parameter("Username")] [Description("El nickname")] string username)
    {
        await ctx.DeferEphemeralAsync();

        if (await EsGrinchAsync(ctx, member)) return;

        string? nicknameAnterior = member.Nickname;

        // Se aplica antes de guardarlo: si Discord lo rechaza, la tarea por minuto fallaría siempre.
        await member.ModifyAsync(x => x.Nickname = username);
        await nicknamesPermanentesRepository.Upsert(member.Id, username, nicknameAnterior);

        await ctx.FollowupAsync(new DiscordFollowupMessageBuilder()
            .WithContent($"El usuario {member.Username} ahora tiene el nickname permanente '{username}'")
            .AsEphemeral());
    }

    [Command("permanent_username_remove")]
    [Description("Remove permanent username")]
    public async Task RemovePermanentUsername(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario del que quieres que tenga el nickname permanente")] DiscordMember member)
    {
        await ctx.DeferEphemeralAsync();

        if (await EsGrinchAsync(ctx, member)) return;

        if (await nicknamesPermanentesRepository.Delete(member.Id) is not { } permanente)
        {
            await ctx.FollowupAsync(new DiscordFollowupMessageBuilder()
                .WithContent($"El usuario {member.Username} no tiene un nickname permanente")
                .AsEphemeral());
            return;
        }

        if (member.Nickname != permanente.NicknameAnterior)
            await member.ModifyAsync(x => x.Nickname = permanente.NicknameAnterior ?? string.Empty);

        string restaurado = permanente.NicknameAnterior is null ? "se le quitó el nickname" : $"se le restableció '{permanente.NicknameAnterior}'";
        await ctx.FollowupAsync(new DiscordFollowupMessageBuilder()
            .WithContent($"El usuario {member.Username} ya no tiene el nickname permanente: {restaurado}")
            .AsEphemeral());
    }

    // El grinch tiene su propio nickname forzado y el anterior guardado aparte: cambiarlo ese día los mezclaría.
    private async Task<bool> EsGrinchAsync(SlashCommandContext ctx, DiscordMember member)
    {
        if (member.Roles.All(x => x.Id != config.Roles.Grinch)) return false;

        await ctx.FollowupAsync(new DiscordFollowupMessageBuilder()
            .WithContent($"El usuario {member.Username} es el grinch de hoy. Vuelve a intentarlo cuando termine el día")
            .AsEphemeral());
        return true;
    }
    
    [Command("set_fecha_entrada_usuario")]
    [Description("Registra la fecha de entrada real de un usuario al servidor (hora de Argentina)")]
    public async Task SetFechaEntradaUsuario(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario al que se le registra la fecha de entrada")] DiscordUser usuario,
        [Parameter("Fecha")] [Description("Fecha y hora de entrada en hora de Argentina (dd/MM/yyyy HH:mm)")] string fecha)
    {
        await ctx.DeferEphemeralAsync();

        if (!TryParseHoraLocal(fecha, out DateTime fechaLocal))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"Fecha `{fecha}` invalida (debe ser dd/MM/yyyy HH:mm)")));
            return;
        }

        DateTime fechaUtc = RelojServidor.DesdeHoraLocal(fechaLocal);
        if (fechaUtc > DateTime.UtcNow)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("La fecha de entrada no puede ser futura.")));
            return;
        }

        if (!await usuariosRepository.SetFechaEntrada(usuario.Id, fechaUtc))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"{usuario.Username} no está registrado en la base de datos.")));
            return;
        }

        fechaEntradaState.SetFechaEntrada(usuario.Id, fechaUtc);
        await guildMaintenanceService.ManageFundadores(ctx.Guild!);

        await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .WithContent($"Fecha de entrada de {usuario.Username} registrada: {fechaLocal:dd/MM/yyyy HH:mm} ({Formatter.Timestamp(new DateTimeOffset(fechaUtc), TimestampFormat.LongDateTime)})"));
    }

    [Command("xp_multiplicador_crear")]
    [Description("Multiplica la XP por mensaje entre dos fechas (hora de Argentina). El extra va a 'otros'")]
    public async Task CrearMultiplicadorXp(
        SlashCommandContext ctx,
        [Parameter("Multiplicador")] [Description("Por cuánto se multiplica la XP por mensaje (ej: 1.5, 2, 3)")] double multiplicador,
        [Parameter("Desde")] [Description("Inicio en hora de Argentina (dd/MM/yyyy HH:mm)")] string desde,
        [Parameter("Hasta")] [Description("Fin en hora de Argentina (dd/MM/yyyy HH:mm)")] string hasta)
    {
        await ctx.DeferEphemeralAsync();

        if (!TryParseHoraLocal(desde, out DateTime desdeLocal) || !TryParseHoraLocal(hasta, out DateTime hastaLocal))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("Fecha inválida: el formato es dd/MM/yyyy HH:mm.")));
            return;
        }

        decimal valor = Math.Round((decimal)multiplicador, 2);
        DateTime desdeUtc = RelojServidor.DesdeHoraLocal(desdeLocal);
        DateTime hastaUtc = RelojServidor.DesdeHoraLocal(hastaLocal);
        DateTime ahoraUtc = DateTime.UtcNow;

        string? error = XpMultiplicador.Validar(valor, desdeUtc, hastaUtc, ahoraUtc);
        if (error is not null)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(error)));
            return;
        }

        List<MultiplicadorXp> superpuestos = (await xpMultiplicadoresRepository.ObtenerNoTerminados(ahoraUtc))
            .Where(x => x.UserId is null && XpMultiplicador.SeSuperpone(x, desdeUtc, hastaUtc))
            .ToList();
        long id = await xpMultiplicadoresRepository.Crear(valor, desdeUtc, hastaUtc, null);

        string desc = DescribirMultiplicadorXp(new MultiplicadorXp { Id = id, Multiplicador = valor, Desde = desdeUtc, Hasta = hastaUtc }, ahoraUtc) +
                      $"\n\nSolo alcanza a quienes tengan rango **{XpMultiplicador.RangoMinimo}** o superior y al menos {xpSettings.MultiplicadorAntiguedadMinimaMeses} mes(es) en el servidor. La XP extra por mensaje se suma a la categoría **otros**. Si alguien tiene además una promoción vigente, se multiplican entre sí.";
        if (superpuestos.Count > 0)
            desc += "\n\n⚠️ Se superpone con otros multiplicadores generales (mientras coincidan rige el mayor):\n" +
                    string.Join("\n", superpuestos.Select(x => DescribirMultiplicadorXp(x, ahoraUtc)));

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Multiplicador de XP creado")
            .WithDescription(desc)
            .WithColor(DiscordColor.Green)));
    }

    [Command("xp_promocion_crear")]
    [Description("Da a un usuario un porcentaje extra de XP por mensaje entre dos fechas (hora de Argentina)")]
    public async Task CrearPromocionXp(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario que recibe la promoción")] DiscordUser usuario,
        [Parameter("Porcentaje")] [Description("Porcentaje de XP extra por mensaje (ej: 50 = x1.5, 100 = x2)")] [MinMaxValue(1, 9900)] int porcentaje,
        [Parameter("Desde")] [Description("Inicio en hora de Argentina (dd/MM/yyyy HH:mm)")] string desde,
        [Parameter("Hasta")] [Description("Fin en hora de Argentina (dd/MM/yyyy HH:mm)")] string hasta)
    {
        await ctx.DeferEphemeralAsync();

        if (usuario.IsBot)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("Los bots no ganan XP.")));
            return;
        }

        if (!TryParseHoraLocal(desde, out DateTime desdeLocal) || !TryParseHoraLocal(hasta, out DateTime hastaLocal))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("Fecha inválida: el formato es dd/MM/yyyy HH:mm.")));
            return;
        }

        decimal valor = XpMultiplicador.DesdePorcentaje(porcentaje);
        DateTime desdeUtc = RelojServidor.DesdeHoraLocal(desdeLocal);
        DateTime hastaUtc = RelojServidor.DesdeHoraLocal(hastaLocal);
        DateTime ahoraUtc = DateTime.UtcNow;

        string? error = XpMultiplicador.Validar(valor, desdeUtc, hastaUtc, ahoraUtc);
        if (error is not null)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(error)));
            return;
        }

        long userId = (long)usuario.Id;
        List<MultiplicadorXp> superpuestos = (await xpMultiplicadoresRepository.ObtenerNoTerminados(ahoraUtc))
            .Where(x => (x.UserId is null || x.UserId == userId) && XpMultiplicador.SeSuperpone(x, desdeUtc, hastaUtc))
            .ToList();
        long id = await xpMultiplicadoresRepository.Crear(valor, desdeUtc, hastaUtc, usuario.Id);

        string desc = DescribirMultiplicadorXp(new MultiplicadorXp { Id = id, Multiplicador = valor, Desde = desdeUtc, Hasta = hastaUtc, UserId = userId }, ahoraUtc) +
                      $"\n\n**+{porcentaje}%** de XP por mensaje, sin requisitos de rango ni antigüedad. La XP extra se suma a la categoría **otros**.";
        List<MultiplicadorXp> generales = superpuestos.Where(x => x.UserId is null).ToList();
        if (generales.Count > 0)
            desc += $"\n\n✖️ Coincide con multiplicadores generales (se multiplican entre sí si el usuario tiene rango **{XpMultiplicador.RangoMinimo}** o superior y al menos {xpSettings.MultiplicadorAntiguedadMinimaMeses} mes(es) en el servidor):\n" +
                    string.Join("\n", generales.Select(x => DescribirMultiplicadorXp(x, ahoraUtc)));
        List<MultiplicadorXp> promociones = superpuestos.Where(x => x.UserId is not null).ToList();
        if (promociones.Count > 0)
            desc += "\n\n⚠️ Se superpone con otras promociones del usuario (mientras coincidan rige la mayor):\n" +
                    string.Join("\n", promociones.Select(x => DescribirMultiplicadorXp(x, ahoraUtc)));

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Promoción de XP creada")
            .WithDescription(desc)
            .WithColor(DiscordColor.Green)));
    }

    [Command("xp_multiplicador_lista")]
    [Description("Lista los multiplicadores y promociones de XP por mensaje vigentes y programados")]
    public async Task ListaMultiplicadoresXp(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        DateTime ahoraUtc = DateTime.UtcNow;
        List<MultiplicadorXp> multiplicadores = await xpMultiplicadoresRepository.ObtenerNoTerminados(ahoraUtc);
        MultiplicadorXp? vigente = XpMultiplicador.Vigente(multiplicadores, ahoraUtc);

        string desc = multiplicadores.Count == 0
            ? "No hay multiplicadores vigentes ni programados."
            : $"{Formatter.Bold("Ahora rige en general:")} {(vigente is null ? "ninguno (x1)" : $"x{FormatearMultiplicador(vigente.Multiplicador)} (#{vigente.Id})")}\n\n" +
              string.Join("\n", multiplicadores.Select(x => DescribirMultiplicadorXp(x, ahoraUtc)));

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Multiplicadores de XP por mensaje")
            .WithDescription(desc)
            .WithColor(DiscordEmojiHelper.GetColor())));
    }

    [Command("xp_multiplicador_borrar")]
    [Description("Borra un multiplicador o promoción de XP; si está vigente, termina en el momento")]
    public async Task BorrarMultiplicadorXp(
        SlashCommandContext ctx,
        [Parameter("Multiplicador")] [Description("El multiplicador a borrar")] [SlashAutoCompleteProvider<XpMultiplicadoresAutoCompleteProvider>] long id)
    {
        await ctx.DeferEphemeralAsync();

        if (!await xpMultiplicadoresRepository.Borrar(id))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"No existe el multiplicador #{id}.")));
            return;
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent($"Multiplicador #{id} borrado."));
    }

    [Command("grinch_crear")]
    [Description("Crea un evento grinch: cada día entre las fechas se elige un GRINCH con su multiplicador de XP")]
    public async Task CrearGrinch(
        SlashCommandContext ctx,
        [Parameter("Multiplicador")] [Description("Multiplicador de XP por mensaje del grinch; reemplaza al vigente (ej: 6)")] double multiplicador,
        [Parameter("Desde")] [Description("Primer día del evento (dd/MM/yyyy)")] string desde,
        [Parameter("Hasta")] [Description("Último día del evento, incluido (dd/MM/yyyy)")] string hasta)
    {
        await ctx.DeferEphemeralAsync();

        if (!TryParseDia(desde, out DateOnly desdeDia) || !TryParseDia(hasta, out DateOnly hastaDia))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("Fecha inválida: el formato es dd/MM/yyyy.")));
            return;
        }

        decimal valor = Math.Round((decimal)multiplicador, 2);
        DateOnly hoy = DateOnly.FromDateTime(RelojServidor.Hoy);

        string? error = GrinchPolicy.Validar(valor, desdeDia, hastaDia, hoy);
        if (error is not null)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(error)));
            return;
        }

        GrinchEvento? superpuesto = (await grinchRepository.ObtenerEventosNoTerminados(hoy))
            .FirstOrDefault(x => GrinchPolicy.SeSuperpone(x, desdeDia, hastaDia));
        if (superpuesto is not null)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(
                $"Se superpone con el evento grinch {DescribirGrinchEvento(superpuesto)}: solo puede haber un grinch por día.")));
            return;
        }

        long id = await grinchRepository.CrearEvento(valor, desdeDia, hastaDia);
        GrinchEvento evento = new() { Id = id, Multiplicador = valor, Desde = desdeDia, Hasta = hastaDia };

        string desc = $"{DescribirGrinchEvento(evento)}\n\n" +
                      $"Cada día a las 00:00 (hora de Argentina) se elige un GRINCH entre los de rango **{XpMultiplicador.RangoMinimo}** o superior y al menos {xpSettings.MultiplicadorAntiguedadMinimaMeses} mes(es) en el servidor que más escribieron el día anterior, " +
                      "sin repetir dentro del evento. Durante su día su multiplicador reemplaza al vigente y el extra va a **otros**.";
        if (desdeDia == hoy)
            desc += "\n\nEmpieza hoy: el grinch de hoy se elige en el próximo minuto.";

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Evento grinch creado")
            .WithDescription(desc)
            .WithColor(DiscordColor.Green)));
    }

    [Command("grinch_lista")]
    [Description("Lista los eventos grinch en curso y programados, con los grinches ya elegidos")]
    public async Task ListaGrinch(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        List<GrinchEvento> eventos = await grinchRepository.ObtenerEventosNoTerminados(DateOnly.FromDateTime(RelojServidor.Hoy));
        List<string> bloques = [];
        foreach (GrinchEvento evento in eventos)
        {
            List<GrinchDiario> grinches = await grinchRepository.ObtenerDelEvento(evento.Id);
            string elegidos = grinches.Count == 0
                ? "Sin grinches elegidos todavía."
                : string.Join("\n", grinches.Select(g => $"- {g.Fecha:dd/MM/yyyy}: <@{g.UserId}>"));
            bloques.Add($"{DescribirGrinchEvento(evento)}\n{elegidos}");
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Eventos grinch")
            .WithDescription(bloques.Count == 0 ? "No hay eventos grinch en curso ni programados." : string.Join("\n\n", bloques))
            .WithColor(DiscordColor.Green)));
    }

    [Command("grinch_borrar")]
    [Description("Borra un evento grinch; si tiene un grinch activo, le devuelve el nickname y le saca el rol")]
    public async Task BorrarGrinch(
        SlashCommandContext ctx,
        [Parameter("Evento")] [Description("El evento grinch a borrar")] [SlashAutoCompleteProvider<GrinchEventosAutoCompleteProvider>] long id)
    {
        await ctx.DeferEphemeralAsync();

        await grinchService.FinalizarEvento(ctx.Guild!, id);
        if (!await grinchRepository.BorrarEvento(id))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"No existe el evento grinch #{id}.")));
            return;
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent($"Evento grinch #{id} borrado."));
    }

    [Command("rol_activo_comunidad")]
    [Description("Muestra si un usuario tiene el rol activo en la comunidad y cómo va con cada condición")]
    public async Task RolActivoComunidadUsuario(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario a consultar")] DiscordUser usuario)
    {
        await ctx.DeferEphemeralAsync();

        DiscordMember miembro;
        try
        {
            miembro = await ctx.Guild!.GetMemberAsync(usuario.Id);
        }
        catch (NotFoundException)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"{usuario.Mention} no se encuentra en el servidor")));
            return;
        }

        MensajesDiariosSettings s = mensajesDiariosSettings;
        (DateOnly desde, DateOnly hasta) = RolActivoComunidad.Ventana(DateOnly.FromDateTime(RelojServidor.Hoy), s.RolActivoVentanaDias);
        List<UsuarioMensajes> totales = await mensajesDiariosRepository.ObtenerTotales(desde, hasta, config.Channels.General);
        UsuarioMensajes total = totales.FirstOrDefault(x => x.UserId == (long)miembro.Id) ?? new UsuarioMensajes { UserId = (long)miembro.Id };

        DateTimeOffset fechaEntrada = fechaEntradaState.GetFechaEntrada(miembro.Id, miembro.JoinedAt);
        DateTimeOffset cumpleAntiguedad = fechaEntrada.AddMonths(s.RolActivoAntiguedadMinimaMeses);
        EvaluacionRolActivo evaluacion = RolActivoComunidad.Evaluar(total.Total, total.MaximoEnUnCanal, total.Dias, s.RolActivoMasDeMensajes,
            s.RolActivoMinimoFueraDelCanalPrincipal, s.RolActivoMinimoDias, fechaEntrada, DateTimeOffset.UtcNow, s.RolActivoAntiguedadMinimaMeses);
        bool tieneRol = miembro.Roles.Any(x => x.Id == config.Roles.ActivoEnComunidad);

        static string Check(bool cumple) => cumple ? "✅" : "❌";

        string desc =
            $"{Formatter.Bold("Tiene el rol:")} {(tieneRol ? "Sí" : "No")}\n" +
            $"{Formatter.Bold("Le corresponde:")} {(evaluacion.Corresponde ? "Sí" : "No")}\n" +
            $"Ventana: {desde:dd/MM/yyyy} al {hasta:dd/MM/yyyy} ({s.RolActivoVentanaDias} días, hoy incluido)\n\n" +
            $"{Check(evaluacion.Mensajes)} Mensajes: {total.Total} (más de {s.RolActivoMasDeMensajes})\n" +
            $"{Check(evaluacion.FueraDelCanalPrincipal)} Fuera del canal principal: {total.Total - total.MaximoEnUnCanal} (mínimo {s.RolActivoMinimoFueraDelCanalPrincipal}; " +
            $"canal principal sin contar general: {total.MaximoEnUnCanal})\n" +
            $"{Check(evaluacion.Dias)} Días con mensajes: {total.Dias} (mínimo {s.RolActivoMinimoDias})\n" +
            $"{Check(evaluacion.Antiguedad)} Antigüedad: entró {Formatter.Timestamp(fechaEntrada, TimestampFormat.ShortDate)}, " +
            $"cumple {s.RolActivoAntiguedadMinimaMeses} mes(es) {Formatter.Timestamp(cumpleAntiguedad, TimestampFormat.RelativeTime)}";

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = $"Rol activo en la comunidad: {miembro.DisplayName}",
            Description = desc,
            Color = evaluacion.Corresponde ? DiscordColor.Green : DiscordColor.Red
        }));
    }

    [Command("configurarbienvenida")]
    [Description("Agrega el mensaje de bienvenida")]
    public async Task ConfigurarBienvenida(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        DiscordChannel channel = ctx.Guild!.Channels[config.Channels.Bienvenida];
        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

        DiscordMessageBuilder msgBuilder = new DiscordMessageBuilder()
            .AddEmbed(new DiscordEmbedBuilder()
                .WithThumbnail(imagenes.Logo)
                .WithTitle("Vincula tu AniList")
                .WithDescription(
                    "# Bienvenid@!\n\n" +
                    "Para acceder a los canales del servidor y charlar, es necesario que vincules tu cuenta de AniList.\n" +
                    $"Solo haz click en el botón de abajo y sigue los pasos {umaPoints}")
                .WithColor(DiscordEmojiHelper.GetColor()))
            .AddActionRowComponent(
                new DiscordButtonComponent(DiscordButtonStyle.Success, VinculacionAnilistWeb.IdBoton, "Vincular AniList"));

        await channel.SendMessageAsync(msgBuilder);

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent("Mensaje de bienvenida creado con exito"));
    }

    [Command("configurarcolores")]
    [Description("Agrega el mensaje de colores")]
    public async Task ConfigurarColores(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        DiscordChannel channel = ctx.Guild!.Channels[config.Channels.Colores];

        (string Rango, string Header)[] grupos =
        [
            ("Miembro", "# Colores básicos\nAccesibles para cualquier rango."),
            ("Senpai", "# Colores Avanzados\nAccesibles para rango Senpai."),
            ("Ousama", "# Colores con degradado\nAccesibles para rango Ousama."),
            ("Teiou", "# Colores Premium\nAccesibles para rango Teiou.")
        ];

        int selectIndex = 0;
        foreach ((string rango, string header) in grupos)
        {
            List<BotConfiguration.ColorRangoConfiguration> colores = config.Roles.ColoresRango.Where(x => x.Rango == rango).ToList();
            if (colores.Count == 0) continue;

            DiscordMessageBuilder msgBuilder = new DiscordMessageBuilder().WithContent(header);

            foreach (BotConfiguration.ColorRangoConfiguration[] chunk in colores.Chunk(25))
            {
                List<DiscordSelectComponentOption> options = chunk
                    .Select(c => new DiscordSelectComponentOption(c.Nombre, c.RoleId.ToString()))
                    .ToList();
                msgBuilder.AddActionRowComponent(new DiscordSelectComponent($"colores{++selectIndex}", "Selecciona un color", options));
            }

            await channel.SendMessageAsync(msgBuilder);
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent("Mensaje de colores creado con exito"));
    }

    [Command("ratelimits")]
    [Description("Muestra los ratelimits de APIs que interactual con el bot")]
    public async Task Ratelimits(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        AnilistRateLimit rateLimit;
        try
        {
            rateLimit = await anilistClient.GetRateLimitAsync();
        }
        catch (AnilistNoDisponibleException)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(AnilistErrorEmbed.NoDisponible()));
            return;
        }

        string desc = $"{Formatter.Bold("AniList:")}\n" +
                      $"Limit: {rateLimit.Limit?.ToString() ?? "?"}\n" +
                      $"Remaining: {rateLimit.Remaining?.ToString() ?? "?"}";

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Rate limits",
            Description = desc,
            Color = DiscordEmojiHelper.GetColor()
        }));
    }

    [Command("logs")]
    [Description("Adjunta los logs del día de hoy como archivo de texto")]
    public async Task Logs(SlashCommandContext ctx)
    {
        await ctx.DeferEphemeralAsync();

        string carpeta = Path.Combine(Directory.GetCurrentDirectory(), "logs");
        string patron = $"anilistconenie-{DateTime.Now:yyyyMMdd}*.log";

        string[] archivos = Directory.Exists(carpeta)
            ? Directory.GetFiles(carpeta, patron).OrderBy(x => x).ToArray()
            : [];

        if (archivos.Length == 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent("No hay logs del día de hoy."));
            return;
        }

        List<MemoryStream> streams = [];
        DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
            .WithContent($"Logs del {DateTime.Now:dd-MM-yyyy} ({archivos.Length} archivo/s).");

        foreach (string archivo in archivos)
        {
            MemoryStream ms = new();
            await using (FileStream fs = new(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                await fs.CopyToAsync(ms);
            ms.Position = 0;
            streams.Add(ms);
            builder.AddFile(Path.GetFileName(archivo), ms);
        }

        try
        {
            await ctx.EditResponseAsync(builder);
        }
        finally
        {
            foreach (MemoryStream ms in streams)
                await ms.DisposeAsync();
        }
    }

    private static bool TryParseHoraLocal(string valor, out DateTime local) =>
        DateTime.TryParseExact(valor.Trim(), ["dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out local);

    private static bool TryParseDia(string valor, out DateOnly dia) =>
        DateOnly.TryParseExact(valor.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out dia);

    private static string DescribirGrinchEvento(GrinchEvento evento) =>
        $"{Formatter.Bold($"#{evento.Id} · x{FormatearMultiplicador(evento.Multiplicador)}")} · " +
        $"{evento.Desde.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} → {evento.Hasta.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";

    private static string FormatearMultiplicador(decimal multiplicador) => multiplicador.ToString("0.##", CultureInfo.InvariantCulture);

    private static string DescribirMultiplicadorXp(MultiplicadorXp multiplicador, DateTime ahoraUtc)
    {
        DateTimeOffset desde = new(multiplicador.Desde, TimeSpan.Zero);
        DateTimeOffset hasta = new(multiplicador.Hasta, TimeSpan.Zero);
        string estado = multiplicador.Desde <= ahoraUtc
            ? $"🟢 termina {Formatter.Timestamp(hasta, TimestampFormat.RelativeTime)}"
            : $"⏳ empieza {Formatter.Timestamp(desde, TimestampFormat.RelativeTime)}";

        return $"{Formatter.Bold($"#{multiplicador.Id} · x{FormatearMultiplicador(multiplicador.Multiplicador)}")} · " +
               (multiplicador.UserId is { } userId ? $"🎁 <@{userId}> · " : "") +
               $"{Formatter.Timestamp(desde, TimestampFormat.ShortDateTime)} → {Formatter.Timestamp(hasta, TimestampFormat.ShortDateTime)} ({estado})";
    }
}
