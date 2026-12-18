using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IGrinchRepository
{
    Task<long> CrearEvento(decimal multiplicador, DateOnly desde, DateOnly hasta);

    /// <summary>Los eventos que no terminaron antes de <paramref name="desde"/>: en curso y futuros.</summary>
    Task<List<GrinchEvento>> ObtenerEventosNoTerminados(DateOnly desde);

    Task<bool> BorrarEvento(long id);

    Task<GrinchDiario?> Obtener(DateOnly fecha);

    Task<List<GrinchDiario>> ObtenerDelEvento(long eventoId);

    /// <summary>Grinches de días anteriores a <paramref name="fecha"/> que todavía no se finalizaron.</summary>
    Task<List<GrinchDiario>> ObtenerPendientes(DateOnly fecha);

    /// <summary>Devuelve false si ese día ya tenía grinch.</summary>
    Task<bool> Crear(DateOnly fecha, long eventoId, ulong userId, string? nicknameAnterior);

    Task Finalizar(DateOnly fecha);
}
