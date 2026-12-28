using System.Data;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using AnilistConEnie.Infrastructure.Database;
using Dapper;

namespace AnilistConEnie.Infrastructure.Repositories;

public class AniversarioParticipantesRepository(DbConnectionFactory connectionFactory) : IAniversarioParticipantesRepository
{
    public async Task<List<ParticipanteAniversario>> Lista()
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        return (await connection.QueryAsync<ParticipanteAniversario>(
            "aniversario_participante_lista",
            commandType: CommandType.StoredProcedure)).AsList();
    }

    public async Task Upsert(ulong userId, string? huella)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        await connection.ExecuteAsync(
            "aniversario_participante_upsert",
            new { p_user_id = (long)userId, p_huella = huella },
            commandType: CommandType.StoredProcedure);
    }

    public async Task Borrar(ulong userId)
    {
        using var connection = await connectionFactory.OpenConnectionAsync();
        await connection.ExecuteAsync(
            "aniversario_participante_delete",
            new { p_user_id = (long)userId },
            commandType: CommandType.StoredProcedure);
    }
}
