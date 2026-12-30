using System.Data;
using AnilistConEnie.Infrastructure.Database;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Dapper;

namespace AnilistConEnie.Infrastructure.Repositories;

public class SubidasImagenRepository(DbConnectionFactory connectionFactory) : ISubidasImagenRepository
{
    public async Task<SubidasImagen?> Obtener(ulong userId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<SubidasImagen>(
            "subida_imagen_obtener",
            new { p_user_id = (long)userId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task Upsert(SubidasImagen subidas)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        await connection.ExecuteAsync(
            "subida_imagen_upsert",
            new { p_user_id = subidas.UserId, p_dia = subidas.Dia, p_cantidad = subidas.Cantidad, p_proxima_permitida = subidas.ProximaPermitida },
            commandType: CommandType.StoredProcedure);
    }
}
