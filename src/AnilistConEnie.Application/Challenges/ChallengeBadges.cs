using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Challenges;

/// <summary>
/// Reglas de los badges de un challenge: cuáles se le otorgan a quien lo completa y cómo se corrigen después.
/// </summary>
public static class ChallengeBadges
{
    /// <summary>
    /// Etiqueta con la que se identifica un badge cuando hay que elegir entre varios: su posición (1-based).
    /// </summary>
    public static string Etiqueta(int indice) => $"Badge {indice + 1}";

    /// <summary>
    /// Con más de un badge, quien completa el challenge no necesariamente los obtuvo todos y hay que elegir.
    /// </summary>
    public static bool RequiereEleccion(IReadOnlyCollection<ChallengeBadge> badges) => badges.Count > 1;

    /// <summary>
    /// Badges elegidos a partir de sus posiciones en <paramref name="badges"/>, en el orden original y sin
    /// repetidos; las posiciones inválidas se ignoran.
    /// </summary>
    public static List<ChallengeBadge> Elegidos(IReadOnlyList<ChallengeBadge> badges, IEnumerable<string> indices)
    {
        HashSet<int> validos = [.. indices
            .Select(i => int.TryParse(i, out int n) ? n : -1)
            .Where(n => n >= 0 && n < badges.Count)];

        return [.. badges.Where((_, i) => validos.Contains(i))];
    }

    /// <summary>
    /// De los badges de un challenge, los que el usuario ya tiene, en el orden original.
    /// </summary>
    public static List<ChallengeBadge> DelUsuario(IEnumerable<ChallengeBadge> badges, IEnumerable<UsuarioBadge> delUsuario)
    {
        HashSet<long> asignados = [.. delUsuario.Select(x => x.BadgeId)];
        return [.. badges.Where(x => asignados.Contains(x.Id))];
    }

    /// <summary>
    /// Nombres de los challenges completados cuyos badges se pueden corregir. Quedan afuera los de un solo badge
    /// que el usuario ya tiene: no hay otro para elegir.
    /// </summary>
    public static List<string> Editables(IEnumerable<UsuarioChallenge> completados, IEnumerable<UsuarioBadge> delUsuario)
    {
        HashSet<string> conBadgeUnico = [.. delUsuario.Where(x => x.Total == 1).Select(x => x.Challenge)];
        return [.. completados.Select(x => x.Challenge.Nombre).Where(x => !conBadgeUnico.Contains(x))];
    }

    /// <summary>
    /// Una elección se puede confirmar si tiene al menos un badge y difiere de los que el usuario ya tenía.
    /// </summary>
    public static bool PuedeConfirmarse(IReadOnlyCollection<ChallengeBadge> elegidos, IEnumerable<ChallengeBadge> actuales) =>
        elegidos.Count > 0 && !elegidos.Select(x => x.Id).ToHashSet().SetEquals(actuales.Select(x => x.Id));

    /// <summary>
    /// Etiquetas de los <paramref name="elegidos"/> según su posición en <paramref name="badges"/>, separadas por comas.
    /// </summary>
    public static string Etiquetas(IReadOnlyList<ChallengeBadge> badges, IEnumerable<ChallengeBadge> elegidos)
    {
        HashSet<long> ids = [.. elegidos.Select(x => x.Id)];
        List<string> etiquetas = [.. Enumerable.Range(0, badges.Count).Where(i => ids.Contains(badges[i].Id)).Select(Etiqueta)];
        return etiquetas.Count == 0 ? "(ninguno)" : string.Join(", ", etiquetas);
    }
}
