using System.Net.Http.Json;
using System.Text.Json.Serialization;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Starboard;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Domain.Entities;
using DSharpPlus;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>Arma los mensajes del canal de starboard.</summary>
public class StarboardArmador(StarboardSettings settings, DiscordLogService logService, IHttpClientFactory httpClientFactory)
{
    private const int LargoMaximoDescripcion = 4096;
    private const int LargoMaximoNombreAdjunto = 60;
    private const int LargoMaximoMensaje = 2000;
    private const int LargoMaximoRespondidoEnLinea = 150;
    private const int MaximoImagenes = 4;
    private const string MarcaSpoiler = "||";
    private const string PrefijoSpoiler = "SPOILER_";

    private static readonly DiscordColor ColorDestacado = new("#EEE2A0");
    private static readonly DiscordColor ColorRespondido = new("#393A41");

    public async Task<DiscordMessageBuilder> Publicacion(DiscordGuild guild, DiscordMessage mensaje, DiscordUser autor, int estrellas)
    {
        List<DiscordAttachment> reproducibles = Reproducibles(guild, mensaje);
        Dictionary<string, Stream> archivos = await Descargar(guild, mensaje.Id, reproducibles.ToDictionary(x => x.FileName!, x => x.Url!));

        // Si falló la descarga se publica igual, con el link al original.
        DiscordMessageBuilder builder = Armar(guild, mensaje, autor, estrellas, archivos.Count > 0 ? reproducibles : []);
        return archivos.Count > 0 ? builder.AddFiles(archivos) : builder;
    }

    private async Task<Dictionary<string, Stream>> Descargar(DiscordGuild guild, ulong mensajeId, Dictionary<string, string> urls)
    {
        try
        {
            HttpClient http = httpClientFactory.CreateClient();
            Dictionary<string, Stream> archivos = [];
            foreach ((string nombre, string url) in urls)
                archivos[nombre] = new MemoryStream(await http.GetByteArrayAsync(url));
            return archivos;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            await logService.LogException(guild, ex, $"Starboard - descargar adjuntos de {mensajeId}");
            return [];
        }
    }

    /// <summary>Archivos pegados como link en un mensaje viejo: el link está vencido y hay que pedirle a Discord uno vigente.</summary>
    private async Task<Dictionary<string, Stream>> DescargarPegados(DiscordGuild guild, ulong mensajeId, string texto)
    {
        List<string> links = StarboardMultimedia.ArchivosPegados(texto);
        if (links.Count == 0) return [];

        try
        {
            HttpClient api = httpClientFactory.CreateClient(nameof(StarboardArmador));
            using HttpResponseMessage respuesta = await api.PostAsJsonAsync("attachments/refresh-urls", new { attachment_urls = links });
            respuesta.EnsureSuccessStatusCode();
            LinksRenovados? renovados = await respuesta.Content.ReadFromJsonAsync<LinksRenovados>();

            Dictionary<string, string> urls = [];
            foreach (LinkRenovado link in renovados?.Links ?? [])
                urls.TryAdd(Path.GetFileName(new Uri(link.Url).AbsolutePath), link.Url);
            Dictionary<string, Stream> archivos = await Descargar(guild, mensajeId, urls);
            return archivos.Values.Sum(x => x.Length) <= LimiteSubida(guild.PremiumTier) ? archivos : [];
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            await logService.LogException(guild, ex, $"Starboard - renovar links de {mensajeId}");
            return [];
        }
    }

    private record LinksRenovados([property: JsonPropertyName("refreshed_urls")] List<LinkRenovado> Links);
    private record LinkRenovado([property: JsonPropertyName("refreshed")] string Url);

    public DiscordMessageBuilder Edicion(DiscordGuild guild, DiscordMessage mensaje, DiscordUser autor, int estrellas, DiscordMessage publicado) =>
        Armar(guild, mensaje, autor, estrellas, publicado.Attachments.Count > 0 ? Reproducibles(guild, mensaje) : []);

    /// <summary>Rehace una publicación del starboard externo, para cuando el mensaje original ya no existe.</summary>
    public async Task<DiscordMessageBuilder> Copia(DiscordGuild guild, MensajeDestacado destacado, DiscordMessage publicado)
    {
        string link = Link(guild, destacado.CanalId, destacado.MensajeId);
        DiscordMessageBuilder builder = new DiscordMessageBuilder()
            .WithAllowedMentions(Mentions.None)
            .WithContent(StarboardFormato.Encabezado(destacado.Estrellas, link));

        List<DiscordEmbed> embeds = [..publicado.Embeds];
        Dictionary<string, Stream> archivos = await DescargarPegados(guild, destacado.MensajeId, string.Join('\n', embeds.Select(x => x.Description)));
        if (archivos.Count > 0) builder.AddFiles(archivos);

        if (embeds.Count > 1 && StarboardFormato.AutorExterno(embeds[0].Author?.Name) is (var nombreRespondido, true))
        {
            DiscordEmbed respondido = embeds[0];
            embeds.RemoveAt(0);

            DiscordEmbedBuilder embedRespondido = new DiscordEmbedBuilder()
                .WithAuthor($"Respondiendo a {nombreRespondido}", respondido.Author?.Url?.ToString(), respondido.Author?.IconUrl?.ToString())
                .WithDescription(StringHelper.Recortar(SinArchivosPegados(respondido.Description ?? string.Empty), settings.LargoMaximoRespondido))
                .WithTimestamp(respondido.Timestamp)
                .WithColor(ColorRespondido);
            if (ImagenDe(respondido) is { } imagenRespondido) embedRespondido.WithImageUrl(imagenRespondido);
            builder.AddEmbed(embedRespondido);
        }

        DiscordEmbedAuthor? autor = embeds.FirstOrDefault()?.Author;
        DiscordMember? miembro = guild.Members.GetValueOrDefault(destacado.AutorId);
        DiscordEmbedBuilder embed = new DiscordEmbedBuilder()
            .WithAuthor(miembro?.DisplayName ?? StarboardFormato.AutorExterno(autor?.Name).Nombre, link, miembro?.AvatarUrlPreferido() ?? autor?.IconUrl?.ToString())
            .WithDescription(StringHelper.Recortar(SinArchivosPegados(destacado.Contenido), LargoMaximoDescripcion))
            .WithTimestamp(new DateTimeOffset(destacado.Fecha))
            .WithColor(ColorDestacado)
            .WithUrl(link);

        List<string> imagenes = [..embeds.Select(ImagenDe).OfType<string>().Distinct().Take(MaximoImagenes)];
        if (imagenes.Count > 0) embed.WithImageUrl(imagenes[0]);
        builder.AddEmbed(embed);
        AgregarGaleria(builder, link, imagenes);

        return builder;

        string SinArchivosPegados(string texto) => archivos.Count == 0
            ? texto
            : StarboardMultimedia.ArchivosPegados(texto).Aggregate(texto, (actual, url) => actual.Replace(url, $"📎 {Path.GetFileName(new Uri(url).AbsolutePath)}"));
    }

    private DiscordMessageBuilder Armar(DiscordGuild guild, DiscordMessage mensaje, DiscordUser autor, int estrellas, List<DiscordAttachment> subidos)
    {
        string texto = Texto(mensaje);
        string link = Link(guild, mensaje.ChannelId, mensaje.Id);
        DiscordMessageBuilder builder = new DiscordMessageBuilder()
            .WithAllowedMentions(Mentions.None)
            .WithContent(StarboardFormato.Encabezado(estrellas, link));

        DiscordMessage? respondido = Respondido(mensaje);
        List<string> imagenes = Imagenes(mensaje);
        string? reproductor = Reproductor(mensaje);
        string? reproductorRespondido = respondido is null ? null : Reproductor(respondido);

        // Discord no muestra el reproductor de un link en un mensaje que ya lleva embeds propios.
        if ((reproductor ?? reproductorRespondido) is not null && imagenes.Count == 0 && subidos.Count == 0 && !Adjuntos(mensaje).Any())
        {
            string? respuesta = respondido is null ? null : StarboardFormato.Respuesta(
                Formatter.Sanitize(Nombre(guild, respondido.Author!)), Link(guild, respondido.ChannelId, respondido.Id), Texto(respondido), LargoMaximoRespondidoEnLinea);
            if (reproductorRespondido is not null) respuesta = $"{respuesta} {reproductorRespondido}";

            return builder.WithContent(StarboardFormato.SinEmbeds(
                builder.Content!, respuesta, Formatter.Sanitize(Nombre(guild, autor)), texto, reproductor, LargoMaximoMensaje));
        }

        if (respondido is not null)
            builder.AddEmbed(ArmarEmbed(guild, respondido, respondido.Author!, Texto(respondido), settings.LargoMaximoRespondido, [], "Respondiendo a ")
                .WithColor(ColorRespondido));

        builder.AddEmbed(ArmarEmbed(guild, mensaje, autor, texto, LargoMaximoDescripcion, subidos).WithColor(ColorDestacado).WithUrl(link));

        AgregarGaleria(builder, link, imagenes);

        return builder;
    }

    // Discord agrupa en una galería los embeds que comparten url.
    private static void AgregarGaleria(DiscordMessageBuilder builder, string link, List<string> imagenes)
    {
        foreach (string imagen in imagenes.Skip(1))
            builder.AddEmbed(new DiscordEmbedBuilder().WithUrl(link).WithImageUrl(imagen));
    }

    private static string? ImagenDe(DiscordEmbed embed)
    {
        string? url = (embed.Image?.Url ?? embed.Thumbnail?.Url)?.ToString();
        return url?.StartsWith("http", StringComparison.Ordinal) == true ? StarboardMultimedia.GifDeTenor(url) ?? url : null;
    }

    private static DiscordMessage? Respondido(DiscordMessage mensaje) =>
        mensaje is { MessageType: DiscordMessageType.Reply, ReferencedMessage.Author: not null } ? mensaje.ReferencedMessage : null;

    private static string? Reproductor(DiscordMessage mensaje)
    {
        List<(string, string?)> videos = [..EmbedsDe(mensaje).Where(EsVideo).Select(x => (x.Url!.ToString(), x.Provider?.Name)).Distinct()];
        return videos.Count == 0 ? null : StarboardMultimedia.Reproductor(videos, TieneSpoiler(mensaje));
    }

    private static string Nombre(DiscordGuild guild, DiscordUser usuario) =>
        guild.Members.TryGetValue(usuario.Id, out DiscordMember? miembro) ? miembro.DisplayName : usuario.GlobalName ?? usuario.Username;

    private static DiscordEmbedBuilder ArmarEmbed(DiscordGuild guild, DiscordMessage mensaje, DiscordUser autor, string texto, int largoMaximo,
        List<DiscordAttachment> subidos, string prefijoAutor = "")
    {
        string link = Link(guild, mensaje.ChannelId, mensaje.Id);

        List<string> adjuntos = [..Adjuntos(mensaje)
            .Where(x => !EsImagenVisible(x) && !subidos.Contains(x))
            .Select(x => $"📎 [{StringHelper.Recortar(x.FileName ?? "archivo", LargoMaximoNombreAdjunto)}]({link})")];

        DiscordEmbedBuilder embed = new DiscordEmbedBuilder()
            .WithAuthor($"{prefijoAutor}{Nombre(guild, autor)}", link, autor.AvatarUrlPreferido(guild))
            .WithDescription(StarboardFormato.Descripcion(texto, adjuntos, largoMaximo))
            .WithTimestamp(mensaje.Timestamp);

        if (Imagenes(mensaje).FirstOrDefault() is { } imagen)
            embed.WithImageUrl(imagen);

        return embed;
    }

    // JumpLink apunta a un MD si el hilo no está en caché.
    private static string Link(DiscordGuild guild, ulong canalId, ulong mensajeId) =>
        $"https://discord.com/channels/{guild.Id}/{canalId}/{mensajeId}";

    public static string Texto(DiscordMessage mensaje)
    {
        // En los mensajes de personas los embeds son vistas previas de links, no texto propio.
        IEnumerable<string?> embeds = mensaje.Author?.IsBot == true
            ? mensaje.Embeds.Where(x => !EsVideo(x)).SelectMany(x => new[] { x.Title is null ? null : $"**{x.Title}**", x.Description })
            : [];

        return StarboardFormato.UnirTextos([
            mensaje.Content,
            ..Reenviados(mensaje).Select(x => x.Content),
            mensaje.Poll?.Question.Text,
            ..embeds,
            ..(mensaje.Components is null ? [] : mensaje.FilterComponents<DiscordTextDisplayComponent>()).Select(x => x.Content)
        ]);
    }

    private static List<string> Imagenes(DiscordMessage mensaje)
    {
        // Los de video salen con el reproductor; con un spoiler en el texto, la miniatura lo destaparía.
        IEnumerable<DiscordEmbed> embeds = TieneSpoiler(mensaje) ? [] : EmbedsDe(mensaje).Where(x => !EsVideo(x));
        IEnumerable<DiscordMessageSticker> stickers = (mensaje.Stickers ?? []).Where(x => x.FormatType != DiscordStickerFormat.LOTTIE);

        return [..Adjuntos(mensaje).Where(EsImagenVisible).Select(x => x.Url)
            .Concat(stickers.Select(x => x.StickerUrl))
            .Concat(embeds.Select(ImagenDe))
            .OfType<string>()
            .Distinct()
            .Take(MaximoImagenes)];
    }

    private static IEnumerable<DiscordAttachment> Adjuntos(DiscordMessage mensaje) =>
        mensaje.Attachments.Concat(Reenviados(mensaje).SelectMany(x => x.Attachments ?? []));

    private static List<DiscordAttachment> Reproducibles(DiscordGuild guild, DiscordMessage mensaje)
    {
        long disponible = LimiteSubida(guild.PremiumTier);
        List<DiscordAttachment> reproducibles = [];
        IEnumerable<DiscordAttachment> adjuntos = Respondido(mensaje) is { } respondido ? Adjuntos(mensaje).Concat(Adjuntos(respondido)) : Adjuntos(mensaje);
        foreach (DiscordAttachment adjunto in adjuntos.Where(EsReproducible).DistinctBy(x => x.FileName))
        {
            if (adjunto.FileSize > disponible) continue;
            disponible -= adjunto.FileSize;
            reproducibles.Add(adjunto);
        }

        return reproducibles;
    }

    private static long LimiteSubida(DiscordPremiumTier nivel) => 1024L * 1024 * nivel switch
    {
        DiscordPremiumTier.Tier_3 => 100,
        DiscordPremiumTier.Tier_2 => 50,
        _ => 10
    };

    private static bool EsReproducible(DiscordAttachment adjunto) =>
        adjunto is { FileName: not null, Url: not null, MediaType: not null }
        && (adjunto.MediaType.StartsWith("video/", StringComparison.Ordinal) || adjunto.MediaType.StartsWith("audio/", StringComparison.Ordinal));

    // Los gifs también traen video, pero se muestran como imagen animada.
    private static bool EsVideo(DiscordEmbed embed) =>
        embed is { Video: not null, Url: not null } && StarboardMultimedia.GifDeTenor(embed.Thumbnail?.Url?.ToString()) is null;

    private static bool TieneSpoiler(DiscordMessage mensaje) =>
        mensaje.Content.Contains(MarcaSpoiler) || Reenviados(mensaje).Any(x => x.Content.Contains(MarcaSpoiler));

    private static IEnumerable<DiscordEmbed> EmbedsDe(DiscordMessage mensaje) =>
        mensaje.Embeds.Concat(Reenviados(mensaje).SelectMany(x => x.Embeds ?? []));

    private static IEnumerable<DiscordMessageSnapshotContent> Reenviados(DiscordMessage mensaje) =>
        (mensaje.MessageSnapshots ?? []).Select(x => x.Message).OfType<DiscordMessageSnapshotContent>();

    // Una imagen con spoiler se vería destapada dentro del embed.
    private static bool EsImagenVisible(DiscordAttachment adjunto) =>
        adjunto.MediaType?.StartsWith("image/", StringComparison.Ordinal) == true
        && adjunto.FileName?.StartsWith(PrefijoSpoiler, StringComparison.Ordinal) != true;
}
