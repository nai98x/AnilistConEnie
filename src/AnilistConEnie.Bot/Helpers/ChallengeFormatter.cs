using System.Text;
using AnilistConEnie.Domain.Entities;
using DSharpPlus;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>
/// Arma las descripciones de embed de los challenges: los lista como links con la fecha de vencimiento
/// cuando corresponde, opcionalmente agrupados por si tienen vencimiento.
/// </summary>
public static class ChallengeFormatter
{
    /// <summary>
    /// Una línea por challenge, como link y con la fecha de vencimiento si está disponible.
    /// </summary>
    public static string Lineas(IEnumerable<Challenge> challenges)
    {
        StringBuilder sb = new();
        foreach (Challenge x in challenges)
            AppendLinea(sb, x);
        return sb.ToString();
    }

    /// <summary>
    /// Lista los challenges con la disponibilidad indicada, agrupados en "Por tiempo limitado" y
    /// "Sin limite de tiempo".
    /// </summary>
    public static string ChunkIfDisponibles(List<Challenge> challenges, bool disponible)
    {
        Dictionary<string, List<Challenge>> grupos = [];

        foreach (IGrouping<bool, Challenge> porVencimiento in challenges.Where(x => x.Disponible == disponible).GroupBy(x => x.Vencimiento != null))
            grupos.Add(porVencimiento.Key ? "Por tiempo limitado" : "Sin limite de tiempo", porVencimiento.ToList());

        return BuildDescription(grupos);
    }

    private static string BuildDescription(Dictionary<string, List<Challenge>> grupos)
    {
        StringBuilder sb = new();

        foreach ((string titulo, List<Challenge> challenges) in grupos)
        {
            sb.Append(Formatter.Bold($"{titulo}:")).Append('\n');

            if (challenges.Count > 0)
            {
                foreach (Challenge x in challenges)
                    AppendLinea(sb, x);
            }
            else
            {
                sb.Append("(Sin registros)\n");
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    private static void AppendLinea(StringBuilder sb, Challenge x)
    {
        sb.Append($"[{x.Nombre}]({x.Link})");
        if (x.Vencimiento is { } dt && x.Disponible)
            sb.Append($" (hasta {Formatter.Bold($"{dt.Day}/{dt.Month}/{dt.Year}")})");
        sb.Append('\n');
    }
}
