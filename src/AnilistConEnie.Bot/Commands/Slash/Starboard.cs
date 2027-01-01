using System.ComponentModel;
using System.Globalization;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Starboard;
using AnilistConEnie.Bot.Commands.Framework.Checks;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.ContextChecks;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.Exceptions;

namespace AnilistConEnie.Bot.Commands.Slash;

// Hasta que se abra el canal nuevo: oculto en el menú para quien no es admin, y solo lo ejecuta el dueño.
[Command("starboard")]
[RequirePermissions(DiscordPermission.Administrator)]
[RequireOwner]
public class Starboard(
    StarboardSettings settings,
    ImagenesSettings imagenes,
    IStarboardRepository starboardRepository,
    DiscordBotService discordBotService)
{
    private const int MensajesPorPagina = 5;
    private const int UsuariosPorPagina = 7;
    private const int LargoMaximoResumen = 200;

    [Command("usuario")]
    [Description("Muestra los mensajes destacados de un usuario")]
    public async Task Usuario(SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario del que quieres ver los mensajes; si lo omites, eres tú")] DiscordUser? usuario = null)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferEphemeralAsync();

        usuario ??= ctx.User;
        List<MensajeDestacado> mensajes = await starboardRepository.ObtenerPorUsuario(usuario.Id);
        PuestoStarboard? puesto = (await ObtenerRanking(ctx.Guild!)).FirstOrDefault(x => x.UsuarioId == usuario.Id);
        Perfil perfil = new Perfiles(ctx, imagenes.Logo).De(usuario);

        string resumen = mensajes.Count == 0
            ? string.Empty
            : $"\n{Cantidad(mensajes.Count)} · {mensajes.Sum(x => (long)x.Estrellas).ToSpanish()} ⭐" + (puesto is null ? "" : $" · Puesto #{puesto.Puesto}");

        await DiscordInteractivity.PaginarVistasContainerV2Async(
            ctx,
            [
                new VistaPaginada(string.Empty, () => Task.FromResult(new ContenidoVista(
                    $"## Starboard de {perfil.Nombre}{resumen}",
                    mensajes.Count,
                    i => new DiscordTextDisplayComponent(Fila(ctx.Guild!, i + 1, mensajes[i])),
                    Vacio: "(Todavía no tiene mensajes destacados)")))
            ],
            porPagina: MensajesPorPagina,
            color: DiscordEmojiHelper.GetColor(),
            separarItems: true,
            headerThumbnail: perfil.Avatar);
    }

    [Command("top")]
    [Description("Muestra quiénes juntaron más estrellas en el starboard")]
    public async Task Top(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferEphemeralAsync();

        IReadOnlyList<PuestoStarboard> ranking = await ObtenerRanking(ctx.Guild!);
        Perfiles perfiles = new(ctx, imagenes.Logo);

        int propio = ranking.ToList().FindIndex(x => x.UsuarioId == ctx.User.Id);
        string posicion = propio < 0 ? "No tienes mensajes destacados" : $"Tu posición es #{ranking[propio].Puesto}";

        DiscordComponent Fila(int indice)
        {
            PuestoStarboard puesto = ranking[indice];
            Perfil perfil = perfiles.De(puesto.UsuarioId);
            return new DiscordSectionComponent(
                text: $"### #{puesto.Puesto} {perfil.Nombre}\n{puesto.Estrellas.ToSpanish()} ⭐\n-# {Cantidad(puesto.Mensajes)}"
                    + (perfil.EnServidor ? "" : " · Ya no está en el servidor"),
                accessory: new DiscordThumbnailComponent(perfil.Avatar));
        }

        await DiscordInteractivity.PaginarVistasContainerV2Async(
            ctx,
            [
                new VistaPaginada(string.Empty, () => Task.FromResult(new ContenidoVista(
                    $"## Ranking del starboard\n-# {posicion}",
                    ranking.Count,
                    Fila,
                    Math.Max(0, propio),
                    "(Todavía no hay mensajes destacados)",
                    rango => perfiles.Cargar(ranking.Take(rango).Select(x => x.UsuarioId)))))
            ],
            porPagina: UsuariosPorPagina,
            color: DiscordEmojiHelper.GetColor(),
            separarItems: true,
            headerThumbnail: imagenes.Logo);
    }

    [Command("mensajes")]
    [Description("Muestra los mensajes con más estrellas del servidor")]
    public async Task Mensajes(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferEphemeralAsync();

        Perfiles perfiles = new(ctx, imagenes.Logo);

        async Task<ContenidoVista> CargarAsync(int? anio)
        {
            List<MensajeDestacado> mensajes = await starboardRepository.ObtenerTop(anio, settings.MensajesEnTop);

            DiscordComponent Item(int indice)
            {
                MensajeDestacado mensaje = mensajes[indice];
                Perfil perfil = perfiles.De(mensaje.AutorId);
                return new DiscordSectionComponent(
                    text: Fila(ctx.Guild!, indice + 1, mensaje, perfil.Nombre),
                    accessory: new DiscordThumbnailComponent(perfil.Avatar));
            }

            return new ContenidoVista(
                $"## Mensajes con más estrellas [{Etiqueta(anio).ToUpperInvariant()}]",
                mensajes.Count,
                Item,
                Vacio: "(No hay mensajes destacados en este período)",
                PrepararItems: rango => perfiles.Cargar(mensajes.Take(rango).Select(x => x.AutorId)));
        }

        int creacion = RelojServidor.EnHoraLocal(ctx.Guild!.CreationTimestamp.UtcDateTime).Year;
        int actual = RelojServidor.Hoy.Year;
        List<int?> periodos = [null, .. Enumerable.Range(creacion, actual - creacion + 1).Reverse().Take(24).Select(x => (int?)x)];

        await DiscordInteractivity.PaginarVistasContainerV2Async(
            ctx,
            [.. periodos.Select(x => new VistaPaginada(Etiqueta(x), () => CargarAsync(x)))],
            porPagina: MensajesPorPagina,
            color: DiscordEmojiHelper.GetColor(),
            separarItems: true,
            headerThumbnail: imagenes.Logo);
    }

    private async Task<IReadOnlyList<PuestoStarboard>> ObtenerRanking(DiscordGuild guild) =>
        StarboardRanking.Build(
            await starboardRepository.ObtenerRanking(),
            guild.Members.Values.Where(x => x.IsBot).Select(x => x.Id).ToHashSet());

    private static string Etiqueta(int? anio) => anio?.ToString(CultureInfo.InvariantCulture) ?? "Histórico";

    private static string Cantidad(int mensajes) => mensajes == 1 ? "1 mensaje destacado" : $"{mensajes.ToSpanish()} mensajes destacados";

    private static string Fila(DiscordGuild guild, int numero, MensajeDestacado mensaje, string? autor = null)
    {
        string fecha = Formatter.Timestamp(new DateTimeOffset(mensaje.Fecha), TimestampFormat.LongDate);
        string original = StarboardArmador.Link(guild, mensaje.CanalId, mensaje.MensajeId);
        string publicado = StarboardArmador.Link(guild, mensaje.StarboardCanalId, mensaje.StarboardMensajeId);

        return $"### #{numero} · {StarboardFormato.Estrellas(mensaje.Estrellas)}{(autor is null ? "" : $" · {autor}")}\n"
            + $"{StarboardFormato.Resumen(mensaje.Contenido, LargoMaximoResumen)}\n"
            + $"-# {fecha} · [Mensaje original]({original}) · [Starboard]({publicado})";
    }

    private sealed record Perfil(string Nombre, string Avatar, bool EnServidor);

    /// <summary>Nombre y avatar de los autores: a quienes se fueron del servidor hay que pedírselos a Discord.</summary>
    private sealed class Perfiles(SlashCommandContext ctx, string avatarDesconocido)
    {
        private readonly Dictionary<ulong, DiscordUser?> _exMiembros = [];

        public async Task Cargar(IEnumerable<ulong> ids)
        {
            foreach (ulong id in ids.Where(x => !ctx.Guild!.Members.ContainsKey(x) && !_exMiembros.ContainsKey(x)).Distinct())
            {
                try { _exMiembros[id] = await ctx.Client.GetUserAsync(id); }
                catch (NotFoundException) { _exMiembros[id] = null; }
            }
        }

        public Perfil De(ulong id)
        {
            if (ctx.Guild!.Members.TryGetValue(id, out DiscordMember? miembro)) return De(miembro);

            return _exMiembros.GetValueOrDefault(id) is { } usuario ? De(usuario) : new Perfil("Usuario desconocido", avatarDesconocido, EnServidor: false);
        }

        public Perfil De(DiscordUser usuario) => ctx.Guild!.Members.TryGetValue(usuario.Id, out DiscordMember? miembro)
            ? new Perfil(Formatter.Sanitize(miembro.DisplayName), miembro.AvatarUrlPreferido(), EnServidor: true)
            : new Perfil(Formatter.Sanitize(usuario.GlobalName ?? usuario.Username), usuario.AvatarUrl, EnServidor: false);
    }
}
