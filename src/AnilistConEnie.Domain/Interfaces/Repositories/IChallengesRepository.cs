using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IChallengesRepository
{
    Task<List<Challenge>> GetLista();
    Task<long> Upsert(string nombre, string link, bool disponible, DateTime? vencimiento, int maxCompletados);

    /// <summary>
    /// Suma un completado al usuario acumulando la XP del challenge y, en la misma transacción, le suma esa XP
    /// (total y challenges) y le registra los badges obtenidos. Devuelve la cantidad de completados
    /// resultante, o null si el usuario ya llegó al máximo permitido por el challenge (en ese caso no se suma
    /// XP ni badges).
    /// </summary>
    Task<int?> SetUsuarioChallenge(string nombre, ulong userId, int xp, DateTimeOffset fecha, IReadOnlyList<long> badgeIds);
    Task<List<ChallengeCompletado>> GetListaUsuariosCompletaron(string nombre);
    Task<List<UsuarioChallenge>> GetChallengesUsuario(ulong userId);
    Task<List<ChallengeBadge>> GetBadges(string challenge);

    /// <summary>
    /// Crea (id null) o actualiza el challenge junto con su lista completa de badges, en una sola transacción.
    /// Un badge con id null es nuevo; uno con id conserva sus asignaciones a usuarios aunque cambie la URL.
    /// Devuelve el id del challenge, o null si el id no corresponde a ningún challenge.
    /// </summary>
    Task<long?> Guardar(long? id, string nombre, string link, bool disponible, DateTime? vencimiento, int maxCompletados,
        IReadOnlyList<(long? Id, string Url)> badges);

    Task<List<ChallengeBadgesPendientes>> GetChallengesConBadgesPendientes();
    Task<List<UsuarioSinBadges>> GetUsuariosSinBadges(string challenge);

    /// <summary>
    /// Registra los badges al usuario que completó el challenge (ignora los de otro challenge y los que ya
    /// tenía). Devuelve cuántos se registraron.
    /// </summary>
    Task<int> AsignarBadgesUsuario(string challenge, ulong userId, IReadOnlyList<long> badgeIds);
}
