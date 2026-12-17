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
    /// Agrega el badge al challenge o, si ya tiene uno con ese nombre, actualiza su URL. Devuelve false si
    /// el challenge no existe.
    /// </summary>
    Task<bool> GuardarBadge(string challenge, string nombre, string url);
    Task<bool> QuitarBadge(string challenge, string nombre);
}
