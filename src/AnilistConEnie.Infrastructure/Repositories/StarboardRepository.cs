using System.Data;
using AnilistConEnie.Infrastructure.Database;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Dapper;

namespace AnilistConEnie.Infrastructure.Repositories;

public class StarboardRepository(DbConnectionFactory connectionFactory) : IStarboardRepository
{
    public async Task<MensajeDestacado?> Obtener(ulong mensajeId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<MensajeDestacado>(
            "starboard_obtener",
            new { p_mensaje_id = (long)mensajeId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<List<MensajeDestacado>> ObtenerPendientes(ulong canalId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<MensajeDestacado>(
            "starboard_pendientes",
            new { p_canal_id = (long)canalId },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<List<MensajeDestacado>> ObtenerPorUsuario(ulong autorId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<MensajeDestacado>(
            "starboard_usuario",
            new { p_autor_id = (long)autorId },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<List<MensajeDestacado>> ObtenerTop(int? anio, int limite)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<MensajeDestacado>(
            "starboard_top",
            new { p_anio = anio, p_limite = limite },
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task<List<EstrellasUsuario>> ObtenerRanking()
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<EstrellasUsuario>(
            "starboard_ranking",
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task Upsert(MensajeDestacado mensaje)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        await connection.ExecuteAsync(
            "starboard_upsert",
            new
            {
                p_mensaje_id = (long)mensaje.MensajeId,
                p_canal_id = (long)mensaje.CanalId,
                p_autor_id = (long)mensaje.AutorId,
                p_contenido = mensaje.Contenido,
                p_estrellas = mensaje.Estrellas,
                p_fecha = mensaje.Fecha,
                p_starboard_canal_id = (long)mensaje.StarboardCanalId,
                p_starboard_mensaje_id = (long)mensaje.StarboardMensajeId
            },
            commandType: CommandType.StoredProcedure);
    }
}
