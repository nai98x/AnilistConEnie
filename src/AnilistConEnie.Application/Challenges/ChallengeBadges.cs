using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Challenges;

/// <summary>
/// Reglas de los badges de un challenge: cuántos puede tener y cuáles se le otorgan a quien lo completa.
/// </summary>
public static class ChallengeBadges
{
    public static bool AlcanzoMaximo(IReadOnlyCollection<ChallengeBadge> existentes, int maximo) =>
        existentes.Count >= maximo;

    public static bool EstaCargado(IEnumerable<ChallengeBadge> existentes, string url) =>
        existentes.Any(b => b.Url == url);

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
}
