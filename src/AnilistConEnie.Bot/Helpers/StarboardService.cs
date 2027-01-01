using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.Exceptions;

namespace AnilistConEnie.Bot.Helpers;

public record ResultadoPoblado(int Publicados, int Restantes, IReadOnlyList<MensajeDestacado> Fallidos);

/// <summary>Publica en el canal de starboard los mensajes que juntan ⭐ y mantiene al día su contador.</summary>
public class StarboardService(
    BotConfiguration config,
    StarboardSettings settings,
    StarboardArmador armador,
    DiscordLogService logService,
    IStarboardRepository starboardRepository)
{
    private const int MaximoFallosSeguidos = 5;
    private static readonly TimeSpan EsperaReintento = TimeSpan.FromSeconds(5);
    private static readonly DiscordEmoji Estrella = DiscordEmoji.FromUnicode("⭐");

    // De a un mensaje por vez: dos ⭐ simultáneas publicarían el mismo mensaje dos veces.
    private readonly SemaphoreSlim _turno = new(1, 1);

    public static bool EsEstrella(DiscordEmoji emoji) => emoji == Estrella;

    public async Task Actualizar(DiscordClient client, DiscordGuild guild, ulong canalId, ulong mensajeId)
    {
        await _turno.WaitAsync();
        try
        {
            // Un hilo que no está en caché llega en el evento sin su canal padre.
            DiscordChannel canal = await client.GetChannelAsync(canalId);
            if (!EsDestacable(canal)) return;

            MensajeDestacado? destacado = await starboardRepository.Obtener(mensajeId);
            DiscordMessage mensaje = await canal.GetMessageAsync(mensajeId, skipCache: true);
            int estrellas = await ContarEstrellas(mensaje);

            if (destacado is null)
                await Publicar(guild, mensaje, estrellas);
            else if (destacado.Estrellas != estrellas)
                await Editar(guild, destacado, mensaje, estrellas);
        }
        catch (Exception ex) { await logService.LogException(guild, ex, $"Starboard - mensaje {mensajeId}"); }
        finally { _turno.Release(); }
    }

    /// <summary>Arma la publicación de un mensaje tal como saldría en el starboard, sin publicarla ni guardarla.</summary>
    public async Task<DiscordMessageBuilder> VistaPrevia(DiscordClient client, DiscordGuild guild, ulong canalId, ulong mensajeId)
    {
        DiscordChannel canal = await client.GetChannelAsync(canalId);
        DiscordMessage mensaje = await canal.GetMessageAsync(mensajeId, skipCache: true);
        return await armador.Publicacion(guild, mensaje, mensaje.Author!, await ContarEstrellas(mensaje));
    }

    /// <summary>
    /// Publica en el canal propio, del más viejo al más nuevo, lo guardado que todavía está publicado en otro canal. Cada
    /// mensaje se marca al publicarse, así que se puede cortar y volver a correr. Mientras tanto las ⭐ nuevas esperan su turno.
    /// </summary>
    public async Task<ResultadoPoblado> Poblar(DiscordClient client, DiscordGuild guild, int? cantidad, Func<int, int, Task> informar)
    {
        await _turno.WaitAsync();
        try
        {
            List<MensajeDestacado> pendientes = await starboardRepository.ObtenerPendientes(config.Channels.Starboard);
            List<MensajeDestacado> tanda = [..pendientes.Take(cantidad ?? pendientes.Count)];
            List<MensajeDestacado> fallidos = [];
            int publicados = 0, seguidos = 0;

            foreach (MensajeDestacado destacado in tanda)
            {
                DiscordMessage publicado;
                try
                {
                    publicado = await Republicar(client, guild, destacado);
                }
                catch (Exception ex)
                {
                    await logService.LogException(guild, ex, $"Starboard - poblar mensaje {destacado.MensajeId}", notFoundEsBenigno: false);
                    fallidos.Add(destacado);
                    if (++seguidos == MaximoFallosSeguidos) break;
                    continue;
                }

                seguidos = 0;
                destacado.StarboardCanalId = publicado.ChannelId;
                destacado.StarboardMensajeId = publicado.Id;
                await starboardRepository.Upsert(destacado);
                await informar(++publicados, tanda.Count);
            }

            return new ResultadoPoblado(publicados, pendientes.Count - publicados, fallidos);
        }
        finally { _turno.Release(); }
    }

    private async Task<DiscordMessage> Republicar(DiscordClient client, DiscordGuild guild, MensajeDestacado destacado)
    {
        DiscordChannel starboard = guild.Channels[config.Channels.Starboard];

        for (int intento = 0; intento < 2; intento++)
        {
            try
            {
                DiscordChannel canal = await client.GetChannelAsync(destacado.CanalId);
                DiscordMessage mensaje = await canal.GetMessageAsync(destacado.MensajeId, skipCache: true);
                if (Autor(guild, destacado, mensaje) is not { } autor) break;

                return await starboard.SendMessageAsync(await armador.Publicacion(guild, mensaje, autor, destacado.Estrellas));
            }
            catch (Exception ex) when (ex is NotFoundException or UnauthorizedException) { break; }
            catch (Exception ex)
            {
                await logService.LogException(guild, ex, $"Starboard - poblar mensaje {destacado.MensajeId}, intento {intento + 1}");
                await Task.Delay(EsperaReintento);
            }
        }

        DiscordChannel externo = await client.GetChannelAsync(destacado.StarboardCanalId);
        DiscordMessage publicado = await externo.GetMessageAsync(destacado.StarboardMensajeId, skipCache: true);
        return await starboard.SendMessageAsync(await armador.Copia(guild, destacado, publicado));
    }

    /// <summary>
    /// El autor guardado puede no ser el que figura en el mensaje (cuentas borradas, webhooks en nombre de alguien). Null si
    /// no coinciden y el guardado no está en el servidor.
    /// </summary>
    private static DiscordUser? Autor(DiscordGuild guild, MensajeDestacado destacado, DiscordMessage mensaje) =>
        mensaje.Author!.Id == destacado.AutorId ? mensaje.Author : guild.Members.GetValueOrDefault(destacado.AutorId);

    private bool EsDestacable(DiscordChannel canal)
    {
        if (canal.Type == DiscordChannelType.PrivateThread) return false;

        ulong canalId = canal is DiscordThreadChannel ? canal.ParentId ?? canal.Id : canal.Id;
        return canalId != config.Channels.Starboard && !config.Channels.StarboardExcluidos.Contains(canalId);
    }

    private async Task<int> ContarEstrellas(DiscordMessage mensaje)
    {
        int total = mensaje.Reactions.FirstOrDefault(x => x.Emoji == Estrella)?.Count ?? 0;
        if (total == 0 || settings.ContarEstrellaDelAutor) return total;

        await foreach (DiscordUser usuario in mensaje.GetReactionsAsync(Estrella))
            if (usuario.Id == mensaje.Author!.Id) return total - 1;

        return total;
    }

    private async Task Publicar(DiscordGuild guild, DiscordMessage mensaje, int estrellas)
    {
        if (estrellas < settings.EstrellasMinimas) return;

        DiscordMessage publicado = await guild.Channels[config.Channels.Starboard]
            .SendMessageAsync(await armador.Publicacion(guild, mensaje, mensaje.Author!, estrellas));

        await starboardRepository.Upsert(new MensajeDestacado
        {
            MensajeId = mensaje.Id,
            CanalId = mensaje.ChannelId,
            AutorId = mensaje.Author!.Id,
            Contenido = StarboardArmador.Texto(mensaje),
            Estrellas = estrellas,
            Fecha = mensaje.Timestamp.UtcDateTime,
            StarboardCanalId = publicado.ChannelId,
            StarboardMensajeId = publicado.Id
        });
    }

    private async Task Editar(DiscordGuild guild, MensajeDestacado destacado, DiscordMessage mensaje, int estrellas)
    {
        // Lo publicado por el starboard externo no se puede editar: solo se actualiza en la base.
        if (destacado.StarboardCanalId == config.Channels.Starboard)
        {
            try
            {
                DiscordMessage publicado = await guild.Channels[config.Channels.Starboard].GetMessageAsync(destacado.StarboardMensajeId);
                DiscordMessageBuilder edicion = armador.Edicion(guild, mensaje, Autor(guild, destacado, mensaje) ?? mensaje.Author!, estrellas, publicado);

                // Sin embeds propios, mandar la lista vacía borraría el reproductor que agregó Discord.
                if (edicion.Embeds.Count == 0)
                    await publicado.ModifyAsync(edicion.Content!);
                else
                    await publicado.ModifyAsync(edicion, attachments: publicado.Attachments);
            }
            catch (NotFoundException) { }
        }

        destacado.Contenido = StarboardArmador.Texto(mensaje);
        destacado.Estrellas = estrellas;
        await starboardRepository.Upsert(destacado);
    }
}
