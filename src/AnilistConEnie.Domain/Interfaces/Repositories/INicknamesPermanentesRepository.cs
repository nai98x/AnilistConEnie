using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface INicknamesPermanentesRepository
{
    Task<List<NicknamePermanente>> GetLista();
    Task Upsert(ulong userId, string nickname, string? nicknameAnterior);
    Task<NicknamePermanente?> Delete(ulong userId);
}
