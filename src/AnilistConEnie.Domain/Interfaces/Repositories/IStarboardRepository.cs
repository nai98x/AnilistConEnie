using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IStarboardRepository
{
    Task<MensajeDestacado?> Obtener(ulong mensajeId);
    Task<List<MensajeDestacado>> ObtenerPendientes(ulong canalId);
    Task Upsert(MensajeDestacado mensaje);
}
