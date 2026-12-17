using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Challenges;

/// <summary>
/// Reglas de los badges de un challenge: cuántos puede tener y cuáles se le otorgan a quien lo completa.
/// </summary>
public static class ChallengeBadges
{
    /// <summary>
    /// Si se puede guardar el badge: reemplazar uno existente (mismo nombre) siempre se puede; agregar uno
    /// nuevo, solo mientras el challenge no haya llegado al máximo.
    /// </summary>
    public static bool PuedeGuardar(IReadOnlyCollection<ChallengeBadge> existentes, string nombre, int maximo) =>
        existentes.Any(b => b.Nombre == nombre) || existentes.Count < maximo;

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
