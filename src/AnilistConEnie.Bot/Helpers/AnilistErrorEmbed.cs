using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>Embed reutilizable para informar al usuario que AniList no pudo atender la consulta (caída, sin conexión o rate limit).</summary>
public static class AnilistErrorEmbed
{
    public static DiscordEmbedBuilder NoDisponible() =>
        new()
        {
            Title = "AniList no disponible",
            Description = "No se pudo consultar AniList: la API está caída o saturada. Prueba de nuevo en unos minutos.",
            Color = DiscordColor.Orange
        };
}
