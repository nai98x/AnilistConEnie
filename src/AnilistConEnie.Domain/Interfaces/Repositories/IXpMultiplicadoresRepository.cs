using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IXpMultiplicadoresRepository
{
    Task<long> Crear(decimal multiplicador, DateTime desdeUtc, DateTime hastaUtc);

    /// <summary>Los que no terminaron antes de <paramref name="desdeUtc"/>: vigentes y futuros.</summary>
    Task<List<MultiplicadorXp>> ObtenerNoTerminados(DateTime desdeUtc);

    Task<bool> Borrar(long id);
}
