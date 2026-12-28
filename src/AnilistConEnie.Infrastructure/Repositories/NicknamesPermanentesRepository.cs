using System.Data;
using AnilistConEnie.Infrastructure.Database;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Dapper;

namespace AnilistConEnie.Infrastructure.Repositories;

public class NicknamesPermanentesRepository(DbConnectionFactory connectionFactory) : INicknamesPermanentesRepository
{
    public async Task<List<NicknamePermanente>> GetLista()
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<NicknamePermanente>(
            "nickname_permanente_lista",
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task Upsert(ulong userId, string nickname, string? nicknameAnterior)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        await connection.ExecuteAsync(
            "nickname_permanente_upsert",
            new { p_user_id = (long)userId, p_nickname = nickname, p_nickname_anterior = nicknameAnterior },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<NicknamePermanente?> Delete(ulong userId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<NicknamePermanente>(
            "nickname_permanente_delete",
            new { p_user_id = (long)userId },
            commandType: CommandType.StoredProcedure);
    }
}
