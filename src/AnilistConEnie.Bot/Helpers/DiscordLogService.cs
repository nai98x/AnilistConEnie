using System.Globalization;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Domain.Entities;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.MessageCommands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.TextCommands;
using DSharpPlus.Commands.Processors.UserCommands;
using DSharpPlus.Entities;
using DSharpPlus.Exceptions;
using Microsoft.Extensions.Logging;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>Escritura de mensajes a los canales de log/moderación del servidor.</summary>
public class DiscordLogService(BotConfiguration config, ILogger<DiscordLogService> logger)
{
    public async Task BorrarMensajeUsuarioAnilist(DiscordGuild guild, long oldMessageId)
    {
        DiscordChannel canalPerfiles = guild.Channels[config.Channels.Perfiles];
        try
        {
            DiscordMessage mensaje = await canalPerfiles.GetMessageAsync((ulong)oldMessageId);
            await mensaje.DeleteAsync();
        }
        catch (NotFoundException)
        {
            logger.LogWarning("No se ha podido borrar el mensaje {OldMessageId} del canal de perfiles de Anilist porque no se ha encontrado", oldMessageId);
        }
    }

    public async Task GrabarLogUsuarioIn(DiscordGuild guild, DiscordMember member)
    {
        try
        {
            DiscordChannel channelMiembros = guild.Channels[config.Channels.LogChannelMiembros];

            await channelMiembros.SendMessageAsync(new DiscordEmbedBuilder
            {
                Title = "Un miembro entró al servidor",
                Author = new DiscordEmbedBuilder.EmbedAuthor()
                {
                    IconUrl = member.AvatarUrlPreferido(),
                    Name = member.DisplayName
                },
                Description =
                    $"{member.Mention}\n" +
                    $"- Entró el {Formatter.Timestamp(member.JoinedAt, TimestampFormat.LongDate)}\n" +
                    $"- Cuenta creada el {Formatter.Timestamp(member.CreationTimestamp, TimestampFormat.LongDate)}",
                Footer = new DiscordEmbedBuilder.EmbedFooter()
                {
                    Text = $"ID: {member.Id}"
                },
                Color = DiscordColor.Green
            });
        }
        catch (Exception ex)
        {
            await GrabarLogGeneralError(guild, $"Error al grabar log de usuario que entró al servidor: {ex.Message}\n\n{Formatter.BlockCode(ex.StackTrace ?? string.Empty)}");
        }
    }

    public async Task GrabarLogUsuarioVinculado(DiscordGuild guild, DiscordMember member, string anilistUrl, bool aprobadaManualmente)
    {
        try
        {
            DiscordChannel channelMiembros = guild.Channels[config.Channels.LogChannelMiembros];

            await channelMiembros.SendMessageAsync(new DiscordEmbedBuilder
            {
                Title = aprobadaManualmente
                    ? "Un miembro vinculó su cuenta de AniList [aprobada manualmente]"
                    : "Un miembro vinculó su cuenta de AniList",
                Author = new DiscordEmbedBuilder.EmbedAuthor()
                {
                    IconUrl = member.AvatarUrlPreferido(),
                    Name = member.DisplayName
                },
                Description =
                    $"{member.Mention}\n" +
                    $"- Su {Formatter.MaskedUrl("perfil", new Uri(anilistUrl))} de AniList",
                Footer = new DiscordEmbedBuilder.EmbedFooter()
                {
                    Text = $"ID: {member.Id}"
                },
                Color = DiscordColor.Blurple
            });
        }
        catch (Exception ex)
        {
            await GrabarLogGeneralError(guild, $"Error al grabar log de usuario que vinculó su AniList: {ex.Message}\n\n{Formatter.BlockCode(ex.StackTrace ?? string.Empty)}");
        }
    }

    public async Task GrabarLogSubidaRango(DiscordGuild guild, DiscordMember member, DiscordRole rangoAnterior, DiscordRole rangoNuevo)
    {
        try
        {
            DiscordChannel channelMiembros = guild.Channels[config.Channels.LogChannelMiembros];

            await channelMiembros.SendMessageAsync(new DiscordEmbedBuilder
            {
                Title = "Un miembro subió de rango",
                Author = new DiscordEmbedBuilder.EmbedAuthor()
                {
                    IconUrl = member.AvatarUrlPreferido(),
                    Name = member.DisplayName
                },
                Description =
                    $"{member.Mention}\n" +
                    $"- {rangoAnterior.Mention} → {rangoNuevo.Mention}",
                Footer = new DiscordEmbedBuilder.EmbedFooter()
                {
                    Text = $"ID: {member.Id}"
                },
                Color = DiscordColor.Gold
            });
        }
        catch (Exception ex)
        {
            await GrabarLogGeneralError(guild, $"Error al grabar log de usuario que subió de rango: {ex.Message}\n\n{Formatter.BlockCode(ex.StackTrace ?? string.Empty)}");
        }
    }

    public async Task GrabarLogUsuarioOutAnilist(DiscordGuild guild, DiscordMember member, UsuarioAnilist userAnilist, UserXp rank)
    {
        try
        {
            NumberFormatInfo nfi = new CultureInfo("es-ES", false).NumberFormat;
            nfi.NumberDecimalSeparator = ",";
            nfi.NumberGroupSeparator = ".";
            nfi.NumberDecimalDigits = 0;
            DiscordChannel channelMiembros = guild.Channels[config.Channels.LogChannelMiembros];

            await channelMiembros.SendMessageAsync(new DiscordEmbedBuilder
            {
                Title = "Un miembro se ha ido del servidor",
                Author = new DiscordEmbedBuilder.EmbedAuthor()
                {
                    IconUrl = member.AvatarUrlPreferido(),
                    Name = member.DisplayName
                },
                Description =
                    $"{member.Mention}\n" +
                    $"- Entró el {Formatter.Timestamp(member.JoinedAt, TimestampFormat.LongDate)}\n" +
                    $"- Su {Formatter.MaskedUrl("perfil", new Uri(userAnilist.AnilistURL))} de AniList\n" +
                    $"- XP: {rank.Total.ToString("N", nfi)}\n" +
                    $"- Roles: {string.Join(" ", member.Roles.Select(x => x.Mention))}",
                Footer = new DiscordEmbedBuilder.EmbedFooter()
                {
                    Text = $"ID: {member.Id}"
                },
                Color = DiscordColor.Red
            });
        }
        catch (Exception ex)
        {
            await GrabarLogGeneralError(guild, $"Error al grabar log de usuario que se fue de AniList: {ex.Message}\n\n{Formatter.BlockCode(ex.StackTrace ?? string.Empty)}");
        }
    }

    public async Task GrabarLogModeracion(DiscordGuild guild, DiscordUser objetivo, DiscordUser responsable, AccionModeracion accion, string? motivo)
    {
        DiscordChannel channelMiembros = guild.Channels[config.Channels.LogChannelMiembros];

        IEnumerable<string> lineas =
        [
            objetivo.Mention,
            $"- Responsable: {responsable.Mention}",
            .. accion.Detalles.Select(x => $"- {x}"),
            .. string.IsNullOrWhiteSpace(motivo) ? Array.Empty<string>() : [$"- Motivo: {motivo}"]
        ];

        await channelMiembros.SendMessageAsync(new DiscordEmbedBuilder
        {
            Title = accion.Titulo,
            Author = new DiscordEmbedBuilder.EmbedAuthor()
            {
                IconUrl = objetivo.AvatarUrlPreferido(guild),
                Name = (objetivo as DiscordMember)?.DisplayName ?? objetivo.GlobalName ?? objetivo.Username
            },
            Description = string.Join("\n", lineas),
            Footer = new DiscordEmbedBuilder.EmbedFooter()
            {
                Text = $"ID: {objetivo.Id}"
            },
            Color = accion.Color
        });
    }

    /// <param name="silenciadoHasta">Fin del mute, o null si no se pudo aplicar.</param>
    public async Task AvisarCuentaHackeada(DiscordGuild guild, DiscordMember member, IReadOnlyList<DiscordMessage> mensajes, int borrados, DateTimeOffset? silenciadoHasta)
    {
        const int maxContenido = 1000;

        string contenido = mensajes[0].Content.Replace("```", "'''");
        if (contenido.Length > maxContenido)
            contenido = $"{contenido[..maxContenido]}…";

        string mute = silenciadoHasta is { } hasta
            ? $"Mute hasta: {Formatter.Timestamp(hasta, TimestampFormat.LongDateTime)} ({Formatter.Timestamp(hasta)})"
            : "**No se pudo aplicar el mute**, hay que revisarlo a mano";

        List<string> lineas =
        [
            member.Mention,
            $"- {mute}",
            $"- Mensajes borrados: {borrados} de {mensajes.Count}",
            $"- Canales: {string.Join(" ", mensajes.Select(x => $"<#{x.ChannelId}>").Distinct())}"
        ];

        int adjuntos = mensajes.Sum(x => x.Attachments.Count);
        if (adjuntos > 0)
            lineas.Add($"- Archivos adjuntos: {adjuntos}");

        lineas.Add(string.IsNullOrWhiteSpace(contenido) ? "- Mensaje: sin texto" : $"- Mensaje:\n{Formatter.BlockCode(contenido)}");

        await guild.Channels[config.Channels.Moderacion].SendMessageAsync(new DiscordEmbedBuilder
        {
            Title = "Posible cuenta hackeada",
            Author = new DiscordEmbedBuilder.EmbedAuthor()
            {
                IconUrl = member.AvatarUrlPreferido(),
                Name = member.DisplayName
            },
            Description = string.Join("\n", lineas),
            Footer = new DiscordEmbedBuilder.EmbedFooter()
            {
                Text = $"ID: {member.Id}"
            },
            Color = silenciadoHasta is null ? DiscordColor.Red : DiscordColor.Orange
        });
    }

    public async Task GrabarLogGeneralError(DiscordGuild guild, string descripcion, Exception? excepcion = null)
    {
        logger.LogError(excepcion, "Error no controlado: {Descripcion}", descripcion);
        try
        {
            DiscordChannel channelErrores = guild.Channels[config.Channels.LogChannelError];
            await channelErrores.SendMessageAsync(new DiscordEmbedBuilder
            {
                Title = "Error no controlado",
                Description = descripcion,
                Color = DiscordColor.Red,
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo escribir en el canal de errores");
        }
    }

    public async Task GrabarLogGeneralWarning(DiscordGuild guild, string descripcion)
    {
        logger.LogWarning("Advertencia: {Descripcion}", descripcion);
        try
        {
            DiscordChannel channelErrores = guild.Channels[config.Channels.LogChannelError];
            await channelErrores.SendMessageAsync(new DiscordEmbedBuilder
            {
                Title = "Advertencia",
                Description = descripcion,
                Color = DiscordColor.Yellow,
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo escribir en el canal de errores");
        }
    }

    public async Task GrabarLogComandoEjecutado(CommandContext ctx)
    {
        if (ctx.Guild is null) return;

        try
        {
            string tipo = ctx switch
            {
                TextCommandContext => "Texto",
                UserCommandContext => "Menú de usuario",
                MessageCommandContext => "Menú de mensaje",
                SlashCommandContext => "Slash",
                _ => "Desconocido"
            };

            string argumentos = ctx.Arguments.Count == 0
                ? "Ninguno"
                : string.Join("\n", ctx.Arguments.Select(kv => $"- **{kv.Key.Name}**: {LogRedactor.RedactarValor(kv.Key.Name, kv.Value?.ToString())}"));
            
            logger.LogInformation("Comando ejecutado [{Tipo}]: {Comando} - Usuario: {Usuario} - Canal: {Canal}",
                tipo, ctx.Command.FullName, ctx.User.Username, ctx.Channel.Name);

            bool debug = BotEnvironment.EsDebug;
            if (debug) return;

            DiscordChannel channelInfo = ctx.Guild.Channels[config.Channels.LogChannelInfo];
            await channelInfo.SendMessageAsync(new DiscordEmbedBuilder
            {
                Title = "Comando ejecutado",
                Author = new DiscordEmbedBuilder.EmbedAuthor()
                {
                    IconUrl = ctx.User.AvatarUrlPreferido(ctx.Guild),
                    Name = ctx.User.Username
                },
                Description =
                    $"- Usuario: {ctx.User.Mention}\n" +
                    $"- Canal: {ctx.Channel.Mention}\n" +
                    $"- Tipo: {tipo}\n" +
                    $"- Comando: `{ctx.Command.FullName}`\n" +
                    $"- Argumentos: {argumentos}",
                Footer = new DiscordEmbedBuilder.EmbedFooter()
                {
                    Text = $"ID: {ctx.User.Id}"
                },
                Color = DiscordColor.Blurple
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo escribir el log de comando ejecutado");
        }
    }

    /// <summary>El texto de la confesión llega por un modal, así que no figura entre los argumentos del comando.</summary>
    public async Task GrabarLogConfesion(DiscordGuild guild, DiscordUser autor, string confesion, DiscordMessage mensaje)
    {
        bool debug = BotEnvironment.EsDebug;
        if (debug) return;

        try
        {
            await guild.Channels[config.Channels.LogChannelInfo].SendMessageAsync(new DiscordEmbedBuilder
            {
                Title = "Confesión publicada",
                Author = new DiscordEmbedBuilder.EmbedAuthor()
                {
                    IconUrl = autor.AvatarUrlPreferido(guild),
                    Name = autor.Username
                },
                Description = confesion,
                Footer = new DiscordEmbedBuilder.EmbedFooter()
                {
                    Text = $"ID: {autor.Id}"
                },
                Color = DiscordColor.Blurple
            }
            .AddField("Usuario", autor.Mention, true)
            .AddField("Mensaje", mensaje.JumpLink.ToString(), true));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo escribir el log de la confesión");
        }
    }

    /// <summary>Ejecuta un paso de una secuencia sin que su fallo corte los siguientes. Devuelve si terminó bien.</summary>
    public async Task<bool> IntentarAsync(DiscordGuild guild, string contexto, Func<Task> paso)
    {
        try
        {
            await paso();
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await GrabarLogGeneralError(guild, $"{contexto}: {DescribirError(ex)}\n\n{Formatter.BlockCode(RecortarStackTrace(ex))}", ex);
            return false;
        }
    }

    private static string DescribirError(Exception ex) => ex is BadRequestException rechazo
        ? $"{rechazo.Message} ({rechazo.Code}: {rechazo.JsonMessage}) {StringHelper.Recortar(rechazo.Errors ?? string.Empty, 500)}".TrimEnd()
        : ex.Message;

    private static string RecortarStackTrace(Exception ex)
    {
        string stackTrace = ex.StackTrace ?? string.Empty;
        return stackTrace.Length > 1500 ? stackTrace[..1500] : stackTrace;
    }

    public async Task LogException(DiscordGuild guild, Exception ex, string contexto, bool notFoundEsBenigno = true)
    {
        if (notFoundEsBenigno && ex is NotFoundException)
        {
            logger.LogDebug("{Contexto}: entidad no encontrada ({Message})", contexto, ex.Message);
            return;
        }

        await GrabarLogGeneralError(guild, $"{contexto}: {DescribirError(ex)}\n\n{Formatter.BlockCode(RecortarStackTrace(ex))}", ex);
    }
}
