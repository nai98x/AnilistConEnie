using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Configuration;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

public record UltimoMensaje(ulong Id, ulong CanalId, string Contenido, DateTimeOffset Fecha);

/// <summary>
/// Busca el último mensaje con texto de un usuario con el buscador de Discord
/// (<c>GET /guilds/{id}/messages/search</c>), que DSharpPlus no expone.
/// </summary>
public class UltimoMensajeService(IHttpClientFactory httpClientFactory, BotConfiguration config, DespedidaSettings settings)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    /// <summary>Null si no hay ninguno, entre los más recientes, que se pueda citar.</summary>
    public async Task<UltimoMensaje?> Buscar(DiscordGuild guild, ulong userId)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(settings.TimeoutBusquedaSegundos));

        // El buscador indexa con demora: sin esta espera se perdería lo que escribió justo antes de irse.
        await Task.Delay(TimeSpan.FromSeconds(settings.EsperaIndexadoSegundos), timeout.Token);

        ulong? antesDe = null;

        for (int pagina = 0; pagina < settings.PaginasBusqueda; pagina++)
        {
            Resultado resultado = await Pedir(guild.Id, userId, antesDe, timeout.Token);
            List<Mensaje> mensajes = [..(resultado.Messages ?? []).SelectMany(x => x).OrderByDescending(x => x.Id)];
            if (mensajes.Count == 0) return null;

            Dictionary<ulong, Hilo> hilos = (resultado.Threads ?? []).ToDictionary(x => x.Id);
            Mensaje? elegido = mensajes.FirstOrDefault(x => EsCitable(x, hilos));
            if (elegido != null)
                return new UltimoMensaje(elegido.Id, elegido.ChannelId, elegido.Content, elegido.Timestamp);

            antesDe = mensajes[^1].Id;
        }

        return null;
    }

    private bool EsCitable(Mensaje mensaje, Dictionary<ulong, Hilo> hilos)
    {
        if (mensaje.Type is not (DiscordMessageType.Default or DiscordMessageType.Reply)) return false;
        if (!ContenidoMensaje.TieneTexto(mensaje.Content)) return false;

        ulong canalId = mensaje.ChannelId;
        if (hilos.TryGetValue(canalId, out Hilo? hilo))
        {
            if (hilo.Type == DiscordChannelType.PrivateThread) return false;
            canalId = hilo.ParentId;
        }

        return !config.Channels.SinCita.Contains(canalId);
    }

    private async Task<Resultado> Pedir(ulong guildId, ulong userId, ulong? antesDe, CancellationToken cancellationToken)
    {
        string url = $"guilds/{guildId}/messages/search?author_id={userId}&sort_by=timestamp&sort_order=desc&limit=25";
        if (antesDe != null) url += $"&max_id={antesDe}";

        HttpClient http = httpClientFactory.CreateClient(nameof(UltimoMensajeService));
        while (true)
        {
            using HttpResponseMessage respuesta = await http.GetAsync(url, cancellationToken);

            // 202: el servidor todavía no está indexado.
            if (respuesta.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.TooManyRequests)
            {
                Reintento? reintento = await respuesta.Content.ReadFromJsonAsync<Reintento>(JsonOptions, cancellationToken);
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(reintento?.RetryAfter ?? 0, 1)), cancellationToken);
                continue;
            }

            respuesta.EnsureSuccessStatusCode();
            return await respuesta.Content.ReadFromJsonAsync<Resultado>(JsonOptions, cancellationToken) ?? new Resultado(null, null);
        }
    }

    private record Resultado(List<List<Mensaje>>? Messages, List<Hilo>? Threads);
    private record Mensaje(ulong Id, ulong ChannelId, DiscordMessageType Type, string Content, DateTimeOffset Timestamp);
    private record Hilo(ulong Id, ulong ParentId, DiscordChannelType Type);
    private record Reintento(double RetryAfter);
}
