using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IXpMultiplicadoresRepository
{
    /// <summary>Con <paramref name="userId"/> null es general; si no, solo para ese usuario.</summary>
    Task<long> Crear(decimal multiplicador, DateTime desdeUtc, DateTime hastaUtc, ulong? userId);

    /// <summary>Los que no terminaron antes de <paramref name="desdeUtc"/>: vigentes y futuros.</summary>
    Task<List<MultiplicadorXp>> ObtenerNoTerminados(DateTime desdeUtc);

    Task<bool> Borrar(long id);
}
