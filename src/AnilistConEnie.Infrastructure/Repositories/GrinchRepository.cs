using System.Data;
using AnilistConEnie.Infrastructure.Database;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Dapper;

namespace AnilistConEnie.Infrastructure.Repositories;

public class GrinchRepository(DbConnectionFactory connectionFactory) : IGrinchRepository
{
    public async Task<long> CrearEvento(decimal multiplicador, DateOnly desde, DateOnly hasta)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleAsync<long>(
            "grinch_evento_crear",
            new { p_multiplicador = multiplicador, p_desde = desde, p_hasta = hasta },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<List<GrinchEvento>> ObtenerEventosNoTerminados(DateOnly desde)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<GrinchEvento>(
            "grinch_evento_lista",
            new { p_desde = desde },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<bool> BorrarEvento(long id)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<bool>(
            "grinch_evento_delete",
            new { p_id = id },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<GrinchDiario?> Obtener(DateOnly fecha)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<GrinchDiario>(
            "grinch_obtener",
            new { p_fecha = fecha },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<List<GrinchDiario>> ObtenerDelEvento(long eventoId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<GrinchDiario>(
            "grinch_lista_evento",
            new { p_evento_id = eventoId },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<List<GrinchDiario>> ObtenerPendientes(DateOnly fecha)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<GrinchDiario>(
            "grinch_pendientes",
            new { p_fecha = fecha },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<bool> Crear(DateOnly fecha, long eventoId, ulong userId, string? nicknameAnterior)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleAsync<bool>(
            "grinch_crear",
            new { p_fecha = fecha, p_evento_id = eventoId, p_user_id = (long)userId, p_nickname_anterior = nicknameAnterior },
            commandType: CommandType.StoredProcedure);
    }

    public async Task Finalizar(DateOnly fecha)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        await connection.ExecuteAsync(
            "grinch_finalizar",
            new { p_fecha = fecha },
            commandType: CommandType.StoredProcedure);
    }
}
