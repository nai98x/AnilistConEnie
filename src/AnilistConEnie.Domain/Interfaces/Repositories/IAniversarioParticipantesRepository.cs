using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IAniversarioParticipantesRepository
{
    Task<List<ParticipanteAniversario>> Lista();
    Task Upsert(ulong userId, string? huella);
    Task Borrar(ulong userId);
}
