using System.Data;
using AnilistConEnie.Infrastructure.Database;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Dapper;

namespace AnilistConEnie.Infrastructure.Repositories;

public class XpMultiplicadoresRepository(DbConnectionFactory connectionFactory) : IXpMultiplicadoresRepository
{
    public async Task<long> Crear(decimal multiplicador, DateTime desdeUtc, DateTime hastaUtc, ulong? userId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleAsync<long>(
            "xp_multiplicador_crear",
            new { p_multiplicador = multiplicador, p_desde = desdeUtc, p_hasta = hastaUtc, p_user_id = (long?)userId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<List<MultiplicadorXp>> ObtenerNoTerminados(DateTime desdeUtc)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<MultiplicadorXp>(
            "xp_multiplicador_lista",
            new { p_desde = desdeUtc },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<bool> Borrar(long id)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<bool>(
            "xp_multiplicador_delete",
            new { p_id = id },
            commandType: CommandType.StoredProcedure);
    }
}
