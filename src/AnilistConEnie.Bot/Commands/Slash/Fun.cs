using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnilistConEnie.Application.Charts;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Fun;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Membership;
using AnilistConEnie.Bot.Commands.Framework.Checks;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Exceptions;
using DSharpPlus.Interactivity;
using Microsoft.Extensions.Logging;
using AnilistConEnie.Bot.Extensions;

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("fun")]
public class Fun(
    BotConfiguration config,
    DiscordBotService discordBotService,
    RangoRoles rangoRoles,
    FunService funService,
    DiscordLogService logService,
    BoluditosState boluditosState,
    ConfessionsState confessionsState,
    SubidaImagenService subidaImagenService,
    SubirImagenSettings subirImagenSettings,
    TraduccionSettings traduccionSettings,
    ImagenesSettings imagenes,
    EnlacesSettings enlaces,
    IImagenesUsuariosStorage imagenesUsuariosStorage,
    IUsuariosRepository usuariosRepository,
    IChartRenderer chartRenderer,
    IHttpClientFactory httpClientFactory,
    ILogger<Fun> logger,
    InteractivityExtension interactivity)
{
    private const string SinCumpleRegistrado = "No tienes registrado tu cumpleaños en el servidor. Regístralo con `/usuarios set_birthday` y vuelve a intentarlo.";
    private const string FrameLove = "frame-love.png";
    private const string FuckMarryKillTemplate = "fuckmarrykill.png";

    private static string ImagePath(string fileName) => Path.Join(AppContext.BaseDirectory, "Images", fileName);

    [Command("fakesay")]
    [Description("Usurpa la identidad de un usuario y di algo en su nombre")]
    [RequireKamiSama]
    public async Task FakeSay(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario del que quieres usurpar su identidad")] DiscordUser usuario,
        [Parameter("Mensaje")] [Description("El mensaje a replicar")] string mensaje)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        DiscordMember member = await ctx.Guild!.GetMemberAsync(usuario.Id);

        // Los hilos no tienen webhooks propios: se usa el del canal padre indicando el hilo de destino.
        bool enHilo = ctx.Channel.IsThread && ctx.Channel.ParentId is not null;
        DiscordChannel canal = enHilo ? await ctx.Guild.GetChannelAsync(ctx.Channel.ParentId!.Value) : ctx.Channel;

        // Solo se puede ejecutar un webhook si tenemos su token (los creados por otras apps no lo exponen).
        DiscordWebhook webhook = (await canal.GetWebhooksAsync()).FirstOrDefault(wbhk => wbhk.Name == "AnilistConEnie" && !string.IsNullOrEmpty(wbhk.Token))
                                 ?? await canal.CreateWebhookAsync("AnilistConEnie");

        DiscordWebhookBuilder wBuilder = new DiscordWebhookBuilder()
            .WithContent(mensaje)
            .WithAvatarUrl(member.AvatarUrlPreferido())
            .WithUsername(member.DisplayName)
            .AddMention(new UserMention());

        if (enHilo) wBuilder.WithThreadId(ctx.Channel.Id);

        try
        {
            await webhook.ExecuteAsync(wBuilder);
        }
        catch (NotFoundException)
        {
            // El webhook cacheado ya no existe en Discord: recreamos y reintentamos.
            webhook = await canal.CreateWebhookAsync("AnilistConEnie");
            await webhook.ExecuteAsync(wBuilder);
        }

        await ctx.Interaction.DeleteOriginalResponseAsync();
    }

    [Command("ship")]
    [Description("Elegir la ship de un usuario")]
    public async Task Ship(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario del que quieres ver su ship")] DiscordUser? usuario = null)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        usuario ??= ctx.User;
        List<DiscordMember> candidatos = CandidatosShip(ctx, usuario.Id);
        if (candidatos.Count == 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent("No hay suficientes miembros para shippear."));
            return;
        }

        DiscordMember elegido = candidatos[Random.Shared.Next(candidatos.Count)];
        DiscordMember ctxMiembro = await ctx.Guild!.GetMemberAsync(usuario.Id);

        byte[] imagen = await GenerarImagenShipAsync(usuario.AvatarUrlPreferido(ctx.Guild, MediaFormat.Png, 512), elegido.AvatarUrlPreferido(MediaFormat.Png, 512));

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Shippeo",
            Description = $"Shippeo a {ctxMiembro.Mention} con **{elegido.Mention}** 💘",
            ImageUrl = "attachment://imagen.png"
        }).AddFile("imagen.png", imagen.ToMemoryStream()));
    }

    [Command("ship_random")]
    [Description("Elijo una ship del servidor")]
    public async Task ShipRandom(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<DiscordMember> candidatos = CandidatosShip(ctx, ctx.User.Id);
        if (candidatos.Count < 2)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent("No hay suficientes miembros para shippear."));
            return;
        }

        int indice1 = Random.Shared.Next(candidatos.Count);
        int indice2 = Random.Shared.Next(candidatos.Count - 1);
        if (indice2 >= indice1) indice2++;

        DiscordMember elegido1 = candidatos[indice1];
        DiscordMember elegido2 = candidatos[indice2];

        byte[] imagen = await GenerarImagenShipAsync(elegido1.AvatarUrlPreferido(MediaFormat.Png, 512), elegido2.AvatarUrlPreferido(MediaFormat.Png, 512));

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Shippeo Random",
            Description = $"Shippeo a {elegido1.Mention} con **{elegido2.Mention}** 💘",
            ImageUrl = "attachment://imagen.png"
        }).AddFile("imagen.png", imagen.ToMemoryStream()));
    }

    [Command("true_love")]
    [Description("Elige el amor verdadero de un usuario")]
    public async Task TrueLove(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario del que quieres ver su amor verdadero; si lo omites, eres tú")] DiscordUser? elegido = null)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        DiscordUser usuario = elegido ?? ctx.User;

        await ctx.DeferResponseAsync();

        List<DiscordMember> candidatos = ctx.Guild!.Members.Values
            .Where(m => !m.IsBot && m.Id != usuario.Id && rangoRoles.RangoAPartirDe(m, RangoEnum.Tama, true))
            .ToList();

        TrueLoveResult resultado = TrueLoveCalculator.Calcular(usuario.Id, candidatos.Select(m => m.Id));

        Dictionary<ulong, DiscordMember> porId = candidatos.ToDictionary(m => m.Id);

        DiscordMember match = resultado.MatchId is { } matchId && porId.TryGetValue(matchId, out DiscordMember? matchMember)
            ? matchMember
            : ctx.Member!;
        int maxPorcentaje = resultado.MaxPorcentaje;

        DiscordComponent Fila((ulong Id, int Porcentaje) x)
        {
            if (!porId.TryGetValue(x.Id, out DiscordMember? m))
                return new DiscordTextDisplayComponent($"### {x.Id}\nCon un **{x.Porcentaje}%**");

            return new DiscordSectionComponent(
                text: $"### {m.DisplayName}\nCon un **{x.Porcentaje}%**",
                accessory: new DiscordThumbnailComponent(m.AvatarUrlPreferido()));
        }

        IEnumerable<DiscordComponent> Filas(IReadOnlyList<(ulong Id, int Porcentaje)> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) yield return new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small);
                yield return Fila(items[i]);
            }
        }

        byte[] imagen = await GenerarImagenShipAsync(usuario.AvatarUrlPreferido(ctx.Guild, MediaFormat.Png, 512), match.AvatarUrlPreferido(MediaFormat.Png, 512));

        string enamorado = ctx.Guild.Members.TryGetValue(usuario.Id, out DiscordMember? enamoradoMember) ? enamoradoMember.DisplayName : usuario.Username;

        List<DiscordComponent> componentes =
        [
            new DiscordTextDisplayComponent(
                $"## True love\nEl amor verdadero de {enamorado} es **{match.DisplayName}** con un **{maxPorcentaje}%** 💘"),
            new DiscordMediaGalleryComponent([new DiscordMediaGalleryItem("attachment://imagen.png")]),
            new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Large),
            new DiscordTextDisplayComponent("## Top 3 pretendientes"),
            .. Filas(resultado.Pretendientes),
            new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Large),
            new DiscordTextDisplayComponent("## Top 3 odiados"),
            .. Filas(resultado.Odiados)
        ];

        await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .EnableV2Components()
            .AddContainerComponent(new DiscordContainerComponent(componentes, color: DiscordColor.HotPink))
            .AddFile("imagen.png", imagen.ToMemoryStream()));
    }

    [Command("subirimagen")]
    [Description("Sube una imagen")]
    public async Task SubirImagen(
        SlashCommandContext ctx,
        [Parameter("Imagen")] [Description("Imagen a subir")] DiscordAttachment imagen)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        if (imagen.MediaType is null || !imagen.MediaType.StartsWith("image") || imagen.FileSize > subirImagenSettings.MaxTamanoBytes)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"El archivo debe ser una imagen de hasta {subirImagenSettings.MaxTamanoBytes / (1024 * 1024)} MB")));
            return;
        }

        DateTime hoy = RelojServidor.Hoy;
        DateOnly dia = DateOnly.FromDateTime(hoy);
        ReservaSubida reserva = await subidaImagenService.ReservarAsync(
            ctx.User.Id, DateTime.UtcNow, dia, TimeSpan.FromMinutes(subirImagenSettings.CooldownMinutos), subirImagenSettings.MaxPorDia);
        if (reserva.Estado != EstadoSubida.Permitida)
        {
            string motivo = reserva.Estado == EstadoSubida.CupoAgotado
                ? $"Ya subiste {subirImagenSettings.MaxPorDia} imágenes hoy, el máximo por día. Podrás subir más {Formatter.Timestamp(new DateTimeOffset(RelojServidor.DesdeHoraLocal(hoy.AddDays(1))), TimestampFormat.RelativeTime)}."
                : $"Podrás subir otra imagen {Formatter.Timestamp(new DateTimeOffset(reserva.ProximaPermitida), TimestampFormat.RelativeTime)}.";
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(motivo)));
            return;
        }

        string? clave = null;
        try
        {
            clave = await ProcesarSubidaAsync(ctx, imagen);
        }
        finally
        {
            if (clave is null) await subidaImagenService.DevolverAsync(ctx.User.Id, dia);
        }

        if (clave is null) return;

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Imagen subida con exito")
            .WithDescription($"## Url:\n{Formatter.BlockCode(ImagenUsuarioClave.Url(subirImagenSettings.UrlBase, clave))}")
            .WithImageUrl(imagen.Url!)
            .WithColor(DiscordColor.Green)));
    }

    /// <summary>Descarga, comprime y sube la imagen. Devuelve su clave, o null si no se subió y ya se le avisó al usuario.</summary>
    private async Task<string?> ProcesarSubidaAsync(SlashCommandContext ctx, DiscordAttachment imagen)
    {
        HttpClient client = httpClientFactory.CreateClient();
        client.MaxResponseContentBufferSize = subirImagenSettings.MaxTamanoBytes;
        byte[] bytes = await client.GetByteArrayAsync(imagen.Url);

        if (ImageHelper.ObtenerFormato(bytes) is not { } formato)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("El archivo no es una imagen válida")));
            return null;
        }

        if (CompresorImagen.Comprimir(bytes, formato, subirImagenSettings.LadoMaximo, subirImagenSettings.CalidadWebp) is not { } comprimida)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(
                "La imagen tiene metadatos, que pueden incluir la ubicación, y no se pudieron quitar. Prueba con una versión más pequeña.")));
            return null;
        }

        string clave = ImagenUsuarioClave.Nueva(ctx.User.Id, comprimida.Formato.Extension);

        try
        {
            await imagenesUsuariosStorage.SubirAsync(clave, comprimida.Bytes, comprimida.Formato.ContentType);
        }
        catch (ImagenesStorageException ex)
        {
            logger.LogError(ex, "SubirImagen: no se pudo subir la imagen de {UserId}", ctx.User.Id);
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("No se pudo subir la imagen. Prueba de nuevo en unos minutos.")));
            return null;
        }

        return clave;
    }

    [Command("fuck_marry_kill")]
    [Description("Juego de Fuck, Marry, Kill")]
    public async Task FuckMarryKill(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        Random rnd = Random.Shared;

        List<DiscordMember> miembros = ctx.Guild!.Members.Values
            .Where(x => !x.IsBot && x.Id != ctx.User.Id && rangoRoles.RangoAPartirDe(x, RangoEnum.Tama, true))
            .ToList();

        if (miembros.Count < 3)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent("No hay suficientes miembros para jugar."));
            return;
        }

        DiscordMember elegido1 = miembros[rnd.Next(miembros.Count)];
        DiscordMember elegido2;
        do { elegido2 = miembros[rnd.Next(miembros.Count)]; } while (elegido2.Id == elegido1.Id);
        DiscordMember elegido3;
        do { elegido3 = miembros[rnd.Next(miembros.Count)]; } while (elegido3.Id == elegido1.Id || elegido3.Id == elegido2.Id);

        List<DiscordMember> elegidos = [elegido1, elegido2, elegido3];

        Dictionary<ulong, AccionFmk>? reparto = await PedirRepartoFmkAsync(ctx, elegidos);
        if (reparto is null)
        {
            await ctx.Interaction.DeleteOriginalResponseAsync();
            return;
        }

        DiscordMember usrCasarte = elegidos.First(x => reparto[x.Id] == AccionFmk.Casarse);
        DiscordMember usrCojer = elegidos.First(x => reparto[x.Id] == AccionFmk.Cojer);
        DiscordMember usrMatar = elegidos.First(x => reparto[x.Id] == AccionFmk.Matar);

        HttpClient client = httpClientFactory.CreateClient();
        byte[] imagen = File.ReadAllBytes(ImagePath(FuckMarryKillTemplate));
        imagen = ImageHelper.DrawIntoImage(imagen, await client.GetByteArrayAsync(usrCasarte.AvatarUrlPreferido()), 26, 26);
        imagen = ImageHelper.DrawIntoImage(imagen, await client.GetByteArrayAsync(usrCojer.AvatarUrlPreferido()), 643, 26);
        imagen = ImageHelper.DrawIntoImage(imagen, await client.GetByteArrayAsync(usrMatar.AvatarUrlPreferido()), 1260, 26);

        // La elección ya se publicó con Components V2 y un mensaje no puede dejar de usarlos.
        await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .EnableV2Components()
            .AddContainerComponent(new DiscordContainerComponent(
            [
                new DiscordTextDisplayComponent(
                    $"## Fuck, Marry, Kill\n**{ctx.Member!.DisplayName}** eligió:\n" +
                    $"- Se casó con **{usrCasarte.DisplayName}**\n- Se cojió/folló a **{usrCojer.DisplayName}**\n- Mató a **{usrMatar.DisplayName}**"),
                new DiscordMediaGalleryComponent([new DiscordMediaGalleryItem("attachment://imagen.png")])
            ], color: DiscordEmojiHelper.GetColor()))
            .AddFile("imagen.png", imagen.ToMemoryStream()));
    }

    private enum AccionFmk
    {
        Cojer,
        Casarse,
        Matar
    }

    private async Task<Dictionary<ulong, AccionFmk>?> PedirRepartoFmkAsync(SlashCommandContext ctx, List<DiscordMember> elegidos)
    {
        DateTimeOffset limite = DateTimeOffset.UtcNow.AddMinutes(10);
        Dictionary<ulong, AccionFmk> reparto = [];
        string? modalAbierto = null;
        string aviso = string.Empty;

        while (true)
        {
            DiscordMessage mensaje = await ctx.EditResponseAsync(new DiscordWebhookBuilder()
                .EnableV2Components()
                .AddContainerComponent(new DiscordContainerComponent(
                [
                    new DiscordTextDisplayComponent($"## Fuck, Marry, Kill\n**{ctx.Member!.DisplayName}**, elige con quién te quieres casar, a quién cojer y a quién matar.{aviso}"),
                    new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Large),
                    .. elegidos.Select(x => new DiscordSectionComponent($"### {x.DisplayName}", new DiscordThumbnailComponent(x.AvatarUrlPreferido()))),
                    new DiscordActionRowComponent([new DiscordButtonComponent(DiscordButtonStyle.Primary, "btnElegirFMK", "Elegir")])
                ], color: DiscordEmojiHelper.GetColor())));

            TimeSpan espera = limite - DateTimeOffset.UtcNow;
            if (espera <= TimeSpan.Zero) return null;

            (ComponentInteractionCreatedEventArgs? boton, ModalSubmittedEventArgs? modal) =
                await DiscordInteractivity.EsperarInteraccionAsync(interactivity, mensaje, ctx.User, modalAbierto, haySelect: false, espera);

            if (boton is not null)
            {
                modalAbierto = $"modal-{boton.Interaction.Id}";
                await boton.Interaction.CreateResponseAsync(DiscordInteractionResponseType.Modal, ModalFmk(modalAbierto, elegidos, reparto));
                continue;
            }

            if (modal is null) return null;

            modalAbierto = null;
            await modal.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            reparto = elegidos.ToDictionary(x => x.Id, x => Enum.Parse<AccionFmk>(((RadioGroupModalSubmission)modal.Values[$"{x.Id}"]).Value!));
            if (reparto.Values.Distinct().Count() == elegidos.Count) return reparto;

            aviso = "\n\n⚠️ Debes elegir una opción distinta para cada persona. Vuelve a intentarlo.";
        }
    }

    private static DiscordModalBuilder ModalFmk(string modalId, List<DiscordMember> elegidos, Dictionary<ulong, AccionFmk> reparto)
    {
        DiscordModalBuilder modal = new DiscordModalBuilder()
            .WithCustomId(modalId)
            .WithTitle("Fuck, Marry, Kill");

        foreach (DiscordMember miembro in elegidos)
        {
            modal.AddRadioGroup(new DiscordRadioGroupComponent($"{miembro.Id}",
                Enum.GetValues<AccionFmk>().Select(x => new DiscordRadioGroupOption(x.ToString(), x.ToString(), null,
                    reparto.TryGetValue(miembro.Id, out AccionFmk previa) && previa == x)).ToList(), true), miembro.DisplayName);
        }

        return modal;
    }

    [Command("boludometro")]
    [Description("Descubre que tan boludito estas hoy")]
    public async Task Boludometro(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        DiscordMember member = ctx.Member!;

        DateTime hoy = RelojServidor.Hoy;
        Random rnd = new(BoludometroCalculator.Seed(ctx.User.Id, hoy.Year, hoy.Month));
        Dictionary<int, int> puntosPorDia = BoludometroCalculator.GenerarHistorial(
            rnd, hoy.Day, DateTime.DaysInMonth(hoy.Year, hoy.Month));

        int value = puntosPorDia.Last().Value;

        if (value == 100 && !boluditosState.IsBoludito(ctx.User.Id))
        {
            boluditosState.AddBoludito(ctx.User.Id);
            await ctx.Guild!.Channels[config.Channels.General].SendMessageAsync(new DiscordEmbedBuilder()
                .WithTitle($"{member.DisplayName} ES UN BOLUDITO")
                .WithImageUrl(imagenes.Boludito)
                .WithColor(DiscordColor.Gold));
        }

        double promedio = puntosPorDia.Values.Average();
        KeyValuePair<int, int> max = puntosPorDia.MaxBy(x => x.Value);
        KeyValuePair<int, int> min = puntosPorDia.MinBy(x => x.Value);

        Dictionary<int, int> puntosPorMes = BoludometroCalculator.GenerarHistorialAnual(ctx.User.Id, hoy.Year, hoy.Month, hoy.Day);
        double promedioAnual = puntosPorMes.Values.Average();
        KeyValuePair<int, int> maxMes = puntosPorMes.MaxBy(x => x.Value);
        KeyValuePair<int, int> minMes = puntosPorMes.MinBy(x => x.Value);
        DateTimeFormatInfo formatoFecha = new CultureInfo("es-ES").DateTimeFormat;

        char genero = funService.GetGenero(member);
        DiscordEmoji loreaEste = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.LoreaEste);

        string avatar = member.AvatarUrlPreferido();

        TabV2 Tab(string id, string label, string texto, ImagenTab grafico) =>
            new(id, label, "## Boludómetro", [new DiscordTextDisplayComponent(texto)], "(Sin datos)", DiscordEmojiHelper.GetColor(), avatar, grafico);

        await DiscordInteractivity.SwitchTabsContainerV2Async(ctx,
        [
            Tab("diario", "Diario",
                funService.BoluditoLevel(loreaEste, member, value),
                new ImagenTab("boludometrogauge.png", () => chartRenderer.RenderAsync(FunCharts.BoludoGauge(value)))),
            Tab("mensual", "Mensual",
                $"**{member.DisplayName}** este mes fue un {promedio:0}% bolud{genero}\n\n" +
                $"- Su día de menor boludez fue el **{min.Key}/{hoy.Month}** siendo un **{min.Value:0}% bolud{genero}**\n" +
                $"- Su día de mayor boludez fue el **{max.Key}/{hoy.Month}** siendo un **{max.Value:0}% bolud{genero}**\n" +
                "-# La gráfica se resetea mensualmente.",
                new ImagenTab("boludometromensual.png",
                    () => chartRenderer.RenderAsync(FunCharts.BoludoLine(member.DisplayName, puntosPorDia.Keys, puntosPorDia.Values)))),
            Tab("anual", "Anual",
                $"**{member.DisplayName}** este año fue un {promedioAnual:0}% bolud{genero}\n\n" +
                $"- Su mes de menor boludez fue **{formatoFecha.GetMonthName(minMes.Key)}** siendo un **{minMes.Value:0}% bolud{genero}**\n" +
                $"- Su mes de mayor boludez fue **{formatoFecha.GetMonthName(maxMes.Key)}** siendo un **{maxMes.Value:0}% bolud{genero}**\n" +
                "-# La gráfica se resetea anualmente.",
                new ImagenTab("boludometroanual.png",
                    () => chartRenderer.RenderAsync(FunCharts.BoludoLine(member.DisplayName, puntosPorMes.Keys, puntosPorMes.Values))))
        ], porPagina: 1);
    }

    [Command("boludito_daily")]
    [Description("Descubre quien es la persona mas boludita del dia en el servidor")]
    public async Task BoluditoDaily(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        IEnumerable<ulong> candidatos = ctx.Guild!.Members.Values
            .Where(m => !m.IsBot && m.Roles.Any(r => r.Id == config.Roles.ActivoEnComunidad))
            .Select(m => m.Id);

        DateTime hoy = RelojServidor.Hoy;

        if (BoludometroCalculator.BoluditoDelDia(candidatos, hoy.Year, hoy.Month, hoy.Day) is not { } boludito)
        {
            await ctx.ResponderErrorAsync("No hay miembros activos en la comunidad.");
            return;
        }

        DiscordMember member = ctx.Guild.Members[boludito.UserId];
        const string gaugeFile = "boluditodaily.png";
        byte[] gaugeImage = await chartRenderer.RenderAsync(FunCharts.BoludoGauge(boludito.Valor));

        DiscordEmbed embed = new DiscordEmbedBuilder()
            .WithTitle($"Boludit{funService.GetGenero(member)} del día")
            .WithDescription($"El boludómetro de hoy lo encabeza **{member.DisplayName}** con un **{boludito.Valor}%** de boludez.")
            .WithThumbnail(member.AvatarUrlPreferido())
            .WithImageUrl($"attachment://{gaugeFile}")
            .Build();

        await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .AddEmbed(embed)
            .AddFile(gaugeFile, gaugeImage.ToMemoryStream()));
    }

    [Command("horoscopo")]
    [Description("Tu horoscopo diario")]
    public async Task Horoscopo(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<Usuario> cumples = await usuariosRepository.GetCumples();
        Usuario? cumple = cumples.Find(x => x.UserId == (long)ctx.Member!.Id);

        if (cumple is null || !CumpleCalculator.EsFechaValida(cumple.CumpleDia!.Value, cumple.CumpleMes!.Value))
        {
            await ctx.ResponderErrorAsync(SinCumpleRegistrado);
            return;
        }

        SignoZodiacal signo = FunService.GetSignoByBirthday(cumple.CumpleDia.Value, cumple.CumpleMes.Value);
        string signoStrEnglish = signo.ToString().ToLowerInvariant();
        string signoStr = ((Enum)signo).GetDescription();
        DiscordEmoji emote = FunService.EmoteOfSignoZodiacal(signo);

        string diaString = RelojServidor.Hoy.ToString("yyyy-MM-dd");
        HttpClient client = httpClientFactory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            $"{enlaces.ApiHoroscopo}?sign={signoStrEnglish}&day={diaString}");

        if (!response.IsSuccessStatusCode)
        {
            await ctx.ResponderErrorAsync("Hubo un error tratando de obtener el horoscopo.");
            return;
        }

        string content = await response.Content.ReadAsStringAsync();
        HoroscopoResponse? horoscopeData = JsonSerializer.Deserialize<HoroscopoResponse>(content, JsonOptions);
        if (horoscopeData?.Data is null)
        {
            await ctx.ResponderErrorAsync("Hubo un error tratando de obtener el horoscopo.");
            return;
        }

        string horoscopo = horoscopeData.Data.HoroscopeData;
        DateTime date = DateTime.Parse(horoscopeData.Data.Date, CultureInfo.InvariantCulture);

        Random endMemberSignoDay = new((int)signo + date.DayOfYear + date.Year + (int)ctx.Member!.Id);

        (double rndAmor, double rndSalud, double rndDinero) =
            HoroscopoCalculator.Puntajes((int)signo, date.DayOfYear, date.Year, ctx.Member.Id);

        try
        {
            horoscopo = await TranslationHelper.TranslateAsync(client, traduccionSettings.Url, horoscopo, "en", "es");
        }
        catch (Exception ex)
        {
            // Si el traductor no está disponible mostramos el texto original en inglés de la API.
            logger.LogWarning(ex, "No se pudo traducir el horoscopo, se muestra el texto original en inglés");
        }

        (string Texto, DiscordEmoji Emote) amor = FunService.GetHoroscopoCategoria(CategoriaHoroscopo.Amor, rndAmor, endMemberSignoDay);
        (string Texto, DiscordEmoji Emote) dinero = FunService.GetHoroscopoCategoria(CategoriaHoroscopo.Dinero, rndDinero, endMemberSignoDay);
        (string Texto, DiscordEmoji Emote) bienestar = FunService.GetHoroscopoCategoria(CategoriaHoroscopo.Bienestar, rndSalud, endMemberSignoDay);

        CultureInfo es = new("es-ES");
        string dateSpanish = date.ToString("dddd dd", es) + " de " + date.ToString("MMMM", es) + $" del {date.Year}";

        DiscordEmbedBuilder embed = new DiscordEmbedBuilder()
            .WithColor(DiscordColor.Green)
            .WithTitle(dateSpanish)
            .WithDescription($"# Horóscopo diario\n\n{horoscopo}\n\n" +
                $"### Amor:\n{amor.Emote} {amor.Texto}\n\n" +
                $"### Dinero:\n{dinero.Emote} {dinero.Texto}\n\n" +
                $"### Bienestar:\n{bienestar.Emote} {bienestar.Texto}\n\n" +
                $"### Envía una sugerencia {Formatter.MaskedUrl("aquí", new Uri(enlaces.FormularioHoroscopo), "Formulario de Google para enviar sugerencia de respuesta en apartados amor/dinero/bienestar.")}")
            .WithAuthor($"{signoStr} {emote}")
            .WithFooter("Este horóscopo se basa mayor parte en su signo zodiacal y en menor parte en su persona.")
            .WithThumbnail(ctx.Member.AvatarUrlPreferido());

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(embed));
    }

    [Command("florida_man")]
    [Description("Descubre qué hizo el Florida Man el día de tu cumpleaños")]
    public async Task FloridaMan(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario del que quieres ver su Florida Man")] DiscordUser? usuario = null)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        usuario ??= ctx.User;
        ctx.Guild!.Members.TryGetValue(usuario.Id, out DiscordMember? miembro);
        string nombre = miembro?.DisplayName ?? usuario.Username;

        List<Usuario> cumples = await usuariosRepository.GetCumples();
        Usuario? cumple = cumples.Find(x => x.UserId == (long)usuario.Id);

        if (cumple is null || !CumpleCalculator.EsFechaValida(cumple.CumpleDia!.Value, cumple.CumpleMes!.Value))
        {
            string error = usuario.Id == ctx.User.Id
                ? SinCumpleRegistrado
                : $"{nombre} no tiene registrado su cumpleaños en el servidor.";
            await ctx.ResponderErrorAsync(error);
            return;
        }

        HttpClient client = httpClientFactory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            $"{enlaces.ApiFloridaMan}/{cumple.CumpleMes.Value:D2}/{cumple.CumpleDia.Value:D2}.json");

        if (!response.IsSuccessStatusCode)
        {
            await ctx.ResponderErrorAsync("Hubo un error tratando de obtener el Florida Man.");
            return;
        }

        string content = await response.Content.ReadAsStringAsync();
        List<FloridaManHeadline> candidatos = (JsonSerializer.Deserialize<List<FloridaManHeadline>>(content, JsonOptions) ?? [])
            .Where(x => FloridaManCalculator.EsFloridaMan(x.Title))
            .ToList();

        if (candidatos.Count == 0)
        {
            await ctx.ResponderErrorAsync("No hay ningún Florida Man para esa fecha.");
            return;
        }

        FloridaManHeadline elegido = candidatos[Random.Shared.Next(candidatos.Count)];
        string titular = elegido.Title;

        try
        {
            titular = await TranslationHelper.TranslateAsync(client, traduccionSettings.Url, titular, "en", "es");
        }
        catch (Exception ex)
        {
            // Si el traductor no está disponible mostramos el texto original en inglés de la API.
            logger.LogWarning(ex, "No se pudo traducir el Florida Man, se muestra el texto original en inglés");
        }

        DateTime fecha = DateTime.Parse(elegido.Date, CultureInfo.InvariantCulture);

        DiscordEmbedBuilder embed = new DiscordEmbedBuilder()
            .WithColor(DiscordColor.Orange)
            .WithTitle($"El Florida Man de {nombre}")
            .WithDescription($"### {titular}\n\n{Formatter.MaskedUrl("Leer la noticia", new Uri(elegido.Url))}")
            .WithFooter($"{fecha.ToString("d 'de' MMMM 'de' yyyy", new CultureInfo("es-ES"))} · {elegido.Source}")
            .WithThumbnail(usuario.AvatarUrlPreferido(ctx.Guild));

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(embed));
    }

    [Command("confesion")]
    [Description("Confiesa algo de forma anónima")]
    public async Task Confesion(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        const string yaConfeso = "Ya confesaste hoy. Podrás volver a hacerlo mañana.";
        if (confessionsState.UserConfessed(ctx.User.Id))
        {
            await ctx.ResponderErrorAsync(yaConfeso);
            return;
        }

        const string campoTexto = "confesion";
        string modalId = $"modal-{ctx.Interaction.Id}";
        await ctx.Interaction.CreateResponseAsync(DiscordInteractionResponseType.Modal, new DiscordModalBuilder()
            .WithCustomId(modalId)
            .WithTitle("Nueva confesión")
            .AddTextInput(new DiscordTextInputComponent(campoTexto, "Escribe tu confesión", null, true, DiscordTextInputStyle.Paragraph, 1, MaxLargoConfesion),
                "Confesión", "Se publica sin tu nombre, pero si reaccionan con la ratita puede revelarse quién la escribió"));

        InteractivityResult<ModalSubmittedEventArgs> modal =
            await interactivity.WaitForModalAsync(modalId, ctx.User, TimeSpan.FromMinutes(14)).EsperandoUsuario();
        if (modal.TimedOut) return;

        DiscordInteraction interaccion = modal.Result.Interaction;
        await interaccion.DeferAsync(true);

        string confesion = DiscordInteractivity.TextoModal(modal.Result, campoTexto);
        string? error = confesion.Length == 0 ? "La confesión no puede estar vacía."
            : confessionsState.UserConfessed(ctx.User.Id) ? yaConfeso
            : null;
        if (error is not null)
        {
            await interaccion.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(error)));
            return;
        }

        DiscordChannel channel = ctx.Guild!.Channels[config.Channels.General];
        DiscordMessage message = await channel.SendMessageAsync(new DiscordEmbedBuilder()
            .WithTitle("Nueva Confesión")
            .WithDescription(confesion)
            .WithFooter("Reacciona con una ratita si quieres saber quien lo confesó")
            .WithColor(DiscordColor.Blue)
            .WithImageUrl(imagenes.Confesiones[NumberHelper.GetNumeroRandom(0, imagenes.Confesiones.Count - 1)]));

        confessionsState.AddDailyConfessionUser(ctx.User.Id, message.Id);
        await logService.GrabarLogConfesion(ctx.Guild, ctx.User, confesion, message);

        await interaccion.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithColor(DiscordColor.Green)
            .WithTitle("Confesión enviada")
            .WithDescription("Tu confesión fue publicada de forma anónima.")));
    }

    // Máximo de Discord para un campo de texto de un modal.
    private const int MaxLargoConfesion = 4000;

    private List<DiscordMember> CandidatosShip(SlashCommandContext ctx, ulong excluirId) =>
        ctx.Guild!.Members.Values
            .Where(x => !x.IsBot && x.Id != excluirId
                        && (ctx.Guild.Id != config.GuildId || rangoRoles.RangoAPartirDe(x, RangoEnum.Tama, true)))
            .ToList();

    private async Task<byte[]> GenerarImagenShipAsync(string avatar1, string avatar2)
    {
        HttpClient client = httpClientFactory.CreateClient();
        byte[] bytes1 = await client.GetByteArrayAsync(avatar1);
        byte[] bytes2 = await client.GetByteArrayAsync(avatar2);

        byte[] merged = ImageHelper.MergeImage(bytes1, bytes2, 1024, 512);
        return ImageHelper.OverlapImage(merged, File.ReadAllBytes(ImagePath(FrameLove)), 1024, 512);
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed class HoroscopoResponse
    {
        [JsonPropertyName("data")] public HoroscopoData? Data { get; set; }
    }

    private sealed class HoroscopoData
    {
        [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;
        [JsonPropertyName("horoscope")] public string HoroscopeData { get; set; } = string.Empty;
    }

    private sealed class FloridaManHeadline
    {
        [JsonPropertyName("title")] public string Title { get; set; } = string.Empty;
        [JsonPropertyName("url")] public string Url { get; set; } = string.Empty;
        [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
        [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;
    }
}
