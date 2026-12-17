using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Challenges;

/// <summary>
/// Clasifica los challenges según el avance de los usuarios. Un challenge sigue pendiente para un
/// usuario mientras lo haya completado menos veces que su máximo permitido.
/// </summary>
public static class ChallengeProgreso
{
    /// <summary>
    /// Challenges que el usuario todavía puede completar.
    /// </summary>
    public static List<Challenge> NoCompletados(IEnumerable<Challenge> todos, IReadOnlyCollection<UsuarioChallenge> completadosDelUsuario) =>
        [.. todos.Where(c => completadosDelUsuario.All(u => u.Challenge.Nombre != c.Nombre || u.Completados < c.MaxCompletados))];

    /// <summary>
    /// De los challenges no completados, los que el usuario no tiene en curso (sin post publicado),
    /// separados según estén disponibles o no.
    /// </summary>
    public static (List<Challenge> Disponibles, List<Challenge> NoDisponibles) SinPost(
        IEnumerable<Challenge> noCompletados, IReadOnlyCollection<Challenge> enCurso)
    {
        List<Challenge> sinPost = [.. noCompletados.Where(c => enCurso.All(e => e.Nombre != c.Nombre))];
        return ([.. sinPost.Where(c => c.Disponible)], [.. sinPost.Where(c => !c.Disponible)]);
    }

    /// <summary>
    /// Participantes de un challenge que todavía no lo completaron todas las veces permitidas.
    /// </summary>
    public static List<UsuarioAnilist> Pendientes(
        IEnumerable<UsuarioAnilist> participantes, IReadOnlyCollection<ChallengeCompletado> completaron, int maxCompletados) =>
        [.. participantes.Where(p => completaron.All(c => c.UserId != p.UserId || c.Completados < maxCompletados))];
}
