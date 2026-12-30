using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Fun;

public enum EstadoSubida { Permitida, EnCooldown, CupoAgotado }

/// <summary>
/// Límites de <c>/fun subirimagen</c>: una espera entre subidas y un cupo diario por usuario.
/// </summary>
public static class SubidaImagenPolicy
{
    public static EstadoSubida Evaluar(SubidasImagen? subidas, DateTime ahoraUtc, DateOnly hoy, int maxPorDia)
    {
        if (subidas is null) return EstadoSubida.Permitida;
        if (subidas.Dia == hoy && subidas.Cantidad >= maxPorDia) return EstadoSubida.CupoAgotado;
        return ahoraUtc < subidas.ProximaPermitida ? EstadoSubida.EnCooldown : EstadoSubida.Permitida;
    }

    public static SubidasImagen Registrar(SubidasImagen? subidas, long userId, DateTime ahoraUtc, DateOnly hoy, TimeSpan cooldown) => new()
    {
        UserId = userId,
        Dia = hoy,
        Cantidad = subidas?.Dia == hoy ? subidas.Cantidad + 1 : 1,
        ProximaPermitida = ahoraUtc + cooldown
    };

    /// <summary>
    /// Devuelve al cupo una subida registrada en <paramref name="dia"/> que no se concretó. La espera se mantiene.
    /// </summary>
    public static SubidasImagen Devolver(SubidasImagen subidas, DateOnly dia) =>
        subidas.Dia == dia && subidas.Cantidad > 0 ? subidas with { Cantidad = subidas.Cantidad - 1 } : subidas;
}
