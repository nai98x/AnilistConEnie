using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IStarboardRepository
{
    Task<MensajeDestacado?> Obtener(ulong mensajeId);
    Task<List<MensajeDestacado>> ObtenerPendientes(ulong canalId);
    Task<List<MensajeDestacado>> ObtenerPorUsuario(ulong autorId);
    Task<List<MensajeDestacado>> ObtenerTop(int? anio, int limite);
    Task<List<EstrellasUsuario>> ObtenerRanking();
    Task Upsert(MensajeDestacado mensaje);
}
