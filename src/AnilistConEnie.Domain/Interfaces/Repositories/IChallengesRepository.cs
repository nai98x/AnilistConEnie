using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IChallengesRepository
{
    Task<List<Challenge>> GetLista();
    Task<long> Upsert(string nombre, string link, bool disponible, DateTime? vencimiento, int maxCompletados);

    /// <summary>
    /// Suma un completado al usuario acumulando la XP del challenge, y le suma esa XP (total y challenges)
    /// en la misma transacción. Devuelve la cantidad de completados resultante, o null si el usuario ya
    /// llegó al máximo permitido por el challenge (en ese caso no se suma XP).
    /// </summary>
    Task<int?> SetUsuarioChallenge(string nombre, ulong userId, int xp, DateTimeOffset fecha);
    Task<List<ChallengeCompletado>> GetListaUsuariosCompletaron(string nombre);
    Task<List<UsuarioChallenge>> GetChallengesUsuario(ulong userId);
    Task<List<ChallengeBadge>> GetBadges(string challenge);

    /// <summary>
    /// Crea (id null) o actualiza el challenge junto con su lista completa de badges, en una sola transacción.
    /// Devuelve el id del challenge, o null si el id no corresponde a ningún challenge.
    /// </summary>
    Task<long?> Guardar(long? id, string nombre, string link, bool disponible, DateTime? vencimiento, int maxCompletados, IReadOnlyList<string> badges);
}
