using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Domain.Entities;
using DSharpPlus;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>
/// Arma las descripciones de embed de los challenges: los lista como links con la fecha de vencimiento
/// cuando corresponde, agrupados por categoría.
/// </summary>
public static class ChallengeFormatter
{
    /// <summary>
    /// Páginas de texto con los challenges bajo un encabezado por categoría, llenando cada página hasta
    /// el límite de la descripción de un embed.
    /// </summary>
    public static List<string> PaginasPorCategoria(IEnumerable<GrupoCategoria> grupos) =>
        PaginadorBloques.Paginar(
            grupos.Select(g => new BloqueTexto($"### {g.Categoria}", [.. g.Challenges.Select(Linea)])),
            DiscordInteractivity.CaracteresDescripcionEmbed);

    private static string Linea(Challenge x)
    {
        string linea = $"[{x.Nombre}]({x.Link})";
        if (x.Vencimiento is { } dt && x.Disponible)
            linea += $" (hasta {Formatter.Bold($"{dt.Day}/{dt.Month}/{dt.Year}")})";
        return linea;
    }
}
