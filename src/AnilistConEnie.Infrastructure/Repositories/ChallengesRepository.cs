using System.Data;
using AnilistConEnie.Infrastructure.Database;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Dapper;

namespace AnilistConEnie.Infrastructure.Repositories;

public class ChallengesRepository(DbConnectionFactory connectionFactory) : IChallengesRepository
{
    public async Task<List<Challenge>> GetLista()
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<Challenge>(
            "challenge_lista",
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<List<UsuarioBadge>> GetBadgesUsuario(ulong userId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<UsuarioBadge>(
            "challenge_usuario_badges_lista",
            new { p_user_id = (long)userId },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<bool> SetBadgesUsuario(string challenge, ulong userId, IReadOnlyList<long> badgeIds)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleAsync<bool>(
            "challenge_usuario_badges_guardar",
            new { p_challenge = challenge, p_user_id = (long)userId, p_badges = badgeIds.ToArray() },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<List<ChallengeBadgePrincipal>> GetBadgesPrincipales()
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<ChallengeBadgePrincipal>(
            "challenge_badge_principales",
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<List<ChallengeCategoria>> GetCategorias()
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<ChallengeCategoria>(
            "challenge_categoria_lista",
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task Cerrar(long id)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        await connection.ExecuteAsync(
            "challenge_cerrar",
            new { p_id = id },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<int?> SetUsuarioChallenge(string nombre, ulong userId, int xp, DateTimeOffset fecha, IReadOnlyList<long> badgeIds)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<int?>(
            "challenge_usuario_completar",
            new { p_nombre = nombre, p_user_id = (long)userId, p_xp = xp, p_fecha = fecha, p_badges = badgeIds.ToArray() },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<List<ChallengeCompletado>> GetListaUsuariosCompletaron(string nombre)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<ChallengeCompletado>(
            "challenge_completados",
            new { p_nombre = nombre },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<List<UsuarioChallenge>> GetChallengesUsuario(ulong userId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<UsuarioChallenge, Challenge, UsuarioChallenge>(
            "challenge_usuario_lista",
            (usuarioChallenge, challenge) =>
            {
                usuarioChallenge.Challenge = challenge;
                return usuarioChallenge;
            },
            new { p_user_id = (long)userId },
            splitOn: "nombre",
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<List<ChallengeBadge>> GetBadges(string challenge)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<ChallengeBadge>(
            "challenge_badge_lista",
            new { p_challenge = challenge },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<long?> Guardar(long? id, string nombre, string link, bool disponible, DateTime? vencimiento, int maxCompletados, long categoriaId,
        IReadOnlyList<(long? Id, string Url)> badges)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<long?>(
            "challenge_guardar",
            new
            {
                p_id = id,
                p_nombre = nombre,
                p_link = link,
                p_disponible = disponible,
                p_vencimiento = vencimiento,
                p_max_completados = maxCompletados,
                p_categoria_id = categoriaId,
                p_badge_ids = badges.Select(b => b.Id).ToArray(),
                p_badge_urls = badges.Select(b => b.Url).ToArray()
            },
            commandType: CommandType.StoredProcedure);
    }
}
