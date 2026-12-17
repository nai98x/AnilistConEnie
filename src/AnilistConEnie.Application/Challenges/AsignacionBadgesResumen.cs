using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Challenges;

/// <summary>
/// Agrupa el resultado de la asignación automática de badges: los challenges de un solo badge (que se
/// asignan solos), los de varios (que requieren elegir a mano qué badges tiene cada usuario) y los que no
/// tienen badges cargados.
/// </summary>
public sealed record AsignacionBadgesResumen(
    IReadOnlyList<AsignacionBadgesChallenge> UnBadge,
    IReadOnlyList<AsignacionBadgesChallenge> VariosBadges,
    IReadOnlyList<AsignacionBadgesChallenge> SinBadges)
{
    public int TotalAsignados => UnBadge.Sum(x => x.Asignados);

    public static AsignacionBadgesResumen De(IEnumerable<AsignacionBadgesChallenge> resultados)
    {
        List<AsignacionBadgesChallenge> lista = [.. resultados];
        return new AsignacionBadgesResumen(
            [.. lista.Where(x => x.Badges == 1)],
            [.. lista.Where(x => x.Badges > 1)],
            [.. lista.Where(x => x.Badges == 0)]);
    }
}
