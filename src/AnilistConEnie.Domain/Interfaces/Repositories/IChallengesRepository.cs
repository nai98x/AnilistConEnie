using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IChallengesRepository
{
    Task<List<Challenge>> GetLista();
    Task<List<ChallengeCategoria>> GetCategorias();
    Task Cerrar(long id);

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
    Task<List<UsuarioBadge>> GetBadgesUsuario(ulong userId);

    /// <summary>
    /// Reemplaza los badges que tiene el usuario en un challenge que ya completó, sin tocar su XP ni la cantidad
    /// de completados. Devuelve false si el usuario no completó ese challenge.
    /// </summary>
    Task<bool> SetBadgesUsuario(string challenge, ulong userId, IReadOnlyList<long> badgeIds);
    Task<List<ChallengeBadgePrincipal>> GetBadgesPrincipales();

    /// <summary>
    /// Crea (id null) o actualiza el challenge junto con su lista completa de badges, en una sola transacción.
    /// Un badge con id null es nuevo; uno con id conserva sus asignaciones a usuarios aunque cambie la URL.
    /// Devuelve el id del challenge, o null si el id no corresponde a ningún challenge.
    /// </summary>
    Task<long?> Guardar(long? id, string nombre, string link, bool disponible, DateTime? vencimiento, int maxCompletados, long categoriaId,
        IReadOnlyList<(long? Id, string Url)> badges);
}
