using System.ComponentModel;
using AnilistConEnie.Application.Fun;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Commands.Framework.AutoComplete;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Exceptions;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using Microsoft.Extensions.Logging;

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("imagenes")]
[Description("Sube imágenes y administra las que subiste")]
public class Imagenes(
    DiscordBotService discordBotService,
    SubidaImagenService subidaImagenService,
    ImagenesUsuarioService imagenesUsuarioService,
    SubirImagenSettings settings,
    IHttpClientFactory httpClientFactory,
    ILogger<Imagenes> logger)
{
    [Command("subir")]
    [Description("Sube una imagen y obtén su link")]
    public async Task Subir(
        SlashCommandContext ctx,
        [Parameter("Imagen")] [Description("Imagen a subir")] DiscordAttachment imagen)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        if (imagen.MediaType is null || !imagen.MediaType.StartsWith("image") || imagen.FileSize > settings.MaxTamanoBytes)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"El archivo debe ser una imagen de hasta {settings.MaxTamanoBytes / (1024 * 1024)} MB")));
            return;
        }

        DateTime hoy = RelojServidor.Hoy;
        DateOnly dia = DateOnly.FromDateTime(hoy);
        ReservaSubida reserva = await subidaImagenService.ReservarAsync(
            ctx.User.Id, DateTime.UtcNow, dia, TimeSpan.FromMinutes(settings.CooldownMinutos), settings.MaxPorDia);
        if (reserva.Estado != EstadoSubida.Permitida)
        {
            string motivo = reserva.Estado == EstadoSubida.CupoAgotado
                ? $"Ya subiste {settings.MaxPorDia} imágenes hoy, el máximo por día. Podrás subir más {Formatter.Timestamp(new DateTimeOffset(RelojServidor.DesdeHoraLocal(hoy.AddDays(1))), TimestampFormat.RelativeTime)}."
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
            .WithTitle("Imagen subida con éxito")
            .WithDescription($"## Url:\n{Formatter.BlockCode(ImagenUsuarioClave.Url(settings.UrlBase, clave))}")
            .WithImageUrl(imagen.Url!)
            .WithColor(DiscordColor.Green)));
    }

    [Command("listar")]
    [Description("Muestra las imágenes que subiste, con sus links")]
    public async Task Listar(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        if (await ObtenerImagenesAsync(ctx) is not { } imagenes) return;

        if (imagenes.Count == 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Tus imágenes")
                .WithDescription("No tienes imágenes subidas. Sube una con `/imagenes subir`.")
                .WithColor(DiscordColor.Blurple)));
            return;
        }

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            imagenes,
            porPagina: 5,
            header: $"## Tus imágenes ({imagenes.Count})\n-# Para eliminar una usa `/imagenes eliminar`",
            renderItem: x =>
            {
                string url = ImagenUsuarioClave.Url(settings.UrlBase, x.Clave);
                string titulo = x.SubidaEl is { } fecha
                    ? Formatter.Timestamp(fecha, TimestampFormat.ShortDateTime)
                    : ImagenUsuarioClave.NombreArchivo(x.Clave);
                return new DiscordSectionComponent(
                    text: $"### {titulo}\n{Formatter.BlockCode(url)}",
                    accessory: new DiscordThumbnailComponent(url));
            },
            separarItems: true);
    }

    [Command("eliminar")]
    [Description("Elimina una imagen que subiste")]
    public async Task Eliminar(
        SlashCommandContext ctx,
        [Parameter("Imagen")] [Description("Imagen a eliminar: elígela de la lista o pega su link")]
        [SlashAutoCompleteProvider<ImagenesUsuarioAutoCompleteProvider>] string imagen)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        if (await ObtenerImagenesAsync(ctx) is not { } imagenes) return;

        // Buscarla entre las propias impide eliminar la de otro usuario pegando su link.
        string clave = ImagenUsuarioClave.DesdeEntrada(settings.UrlBase, imagen);
        if (imagenes.All(x => x.Clave != clave))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(
                "No tienes ninguna imagen subida con ese link. Puedes ver las tuyas con `/imagenes listar`.")));
            return;
        }

        string url = ImagenUsuarioClave.Url(settings.UrlBase, clave);
        bool confirmado = await DiscordInteractivity.GetSiNoInteractivity(
            ctx,
            "¿Eliminar esta imagen?",
            $"Su link dejará de funcionar en todos los lugares donde lo hayas pegado. No se puede deshacer.\n{Formatter.BlockCode(url)}",
            new DiscordEmbedBuilder().WithImageUrl(url).WithColor(DiscordColor.Red).Build(),
            borrarMensaje: true);

        if (!confirmado)
        {
            await ctx.FollowupAsync(new DiscordFollowupMessageBuilder().WithContent("Cancelado: no se eliminó la imagen.").AsEphemeral());
            return;
        }

        try
        {
            await imagenesUsuarioService.EliminarAsync(ctx.User.Id, clave);
        }
        catch (ImagenesStorageException ex)
        {
            logger.LogError(ex, "Imagenes: no se pudo eliminar {Clave}", clave);
            await ctx.FollowupAsync(new DiscordFollowupMessageBuilder()
                .AddEmbed(ErrorEmbed.De("No se pudo eliminar la imagen. Prueba de nuevo en unos minutos."))
                .AsEphemeral());
            return;
        }

        await ctx.FollowupAsync(new DiscordFollowupMessageBuilder()
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Imagen eliminada")
                .WithDescription($"{Formatter.BlockCode(url)}\n-# Puede seguir viéndose un tiempo donde ya se haya cargado.")
                .WithColor(DiscordColor.Green))
            .AsEphemeral());
    }

    /// <summary>Imágenes de quien ejecutó el comando, o null si no se pudieron consultar y ya se le avisó.</summary>
    private async Task<IReadOnlyList<ImagenGuardada>?> ObtenerImagenesAsync(SlashCommandContext ctx)
    {
        try
        {
            return await imagenesUsuarioService.ListarAsync(ctx.User.Id);
        }
        catch (ImagenesStorageException ex)
        {
            logger.LogError(ex, "Imagenes: no se pudieron listar las imágenes de {UserId}", ctx.User.Id);
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("No se pudieron consultar tus imágenes. Prueba de nuevo en unos minutos.")));
            return null;
        }
    }

    /// <summary>Descarga, comprime y sube la imagen. Devuelve su clave, o null si no se subió y ya se le avisó al usuario.</summary>
    private async Task<string?> ProcesarSubidaAsync(SlashCommandContext ctx, DiscordAttachment imagen)
    {
        HttpClient client = httpClientFactory.CreateClient();
        client.MaxResponseContentBufferSize = settings.MaxTamanoBytes;
        byte[] bytes = await client.GetByteArrayAsync(imagen.Url);

        if (ImageHelper.ObtenerFormato(bytes) is not { } formato)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("El archivo no es una imagen válida")));
            return null;
        }

        if (CompresorImagen.Comprimir(bytes, formato, settings.LadoMaximo, settings.CalidadWebp) is not { } comprimida)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(
                "La imagen tiene metadatos, que pueden incluir la ubicación, y no se pudieron quitar. Prueba con una versión más pequeña.")));
            return null;
        }

        string clave = ImagenUsuarioClave.Nueva(ctx.User.Id, comprimida.Formato.Extension);

        try
        {
            await imagenesUsuarioService.SubirAsync(ctx.User.Id, clave, comprimida.Bytes, comprimida.Formato.ContentType);
        }
        catch (ImagenesStorageException ex)
        {
            logger.LogError(ex, "Imagenes: no se pudo subir la imagen de {UserId}", ctx.User.Id);
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("No se pudo subir la imagen. Prueba de nuevo en unos minutos.")));
            return null;
        }

        return clave;
    }
}
