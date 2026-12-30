using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;

namespace AnilistConEnie.Application.Fun;

public sealed record ReservaSubida(EstadoSubida Estado, DateTime ProximaPermitida);

/// <summary>
/// Reserva y devuelve subidas de <c>/fun subirimagen</c>, de a una por vez para que dos simultáneas no pasen el mismo límite.
/// </summary>
public sealed class SubidaImagenService(ISubidasImagenRepository repository)
{
    private readonly SemaphoreSlim _semaforo = new(1, 1);

    public async Task<ReservaSubida> ReservarAsync(ulong userId, DateTime ahoraUtc, DateOnly hoy, TimeSpan cooldown, int maxPorDia)
    {
        await _semaforo.WaitAsync();
        try
        {
            SubidasImagen? actual = await repository.Obtener(userId);
            EstadoSubida estado = SubidaImagenPolicy.Evaluar(actual, ahoraUtc, hoy, maxPorDia);
            if (estado != EstadoSubida.Permitida) return new ReservaSubida(estado, actual!.ProximaPermitida);

            SubidasImagen nueva = SubidaImagenPolicy.Registrar(actual, (long)userId, ahoraUtc, hoy, cooldown);
            await repository.Upsert(nueva);
            return new ReservaSubida(estado, nueva.ProximaPermitida);
        }
        finally
        {
            _semaforo.Release();
        }
    }

    public async Task DevolverAsync(ulong userId, DateOnly dia)
    {
        await _semaforo.WaitAsync();
        try
        {
            if (await repository.Obtener(userId) is { } actual)
                await repository.Upsert(SubidaImagenPolicy.Devolver(actual, dia));
        }
        finally
        {
            _semaforo.Release();
        }
    }
}
