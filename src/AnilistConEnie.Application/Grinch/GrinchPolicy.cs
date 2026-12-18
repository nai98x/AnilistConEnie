using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Grinch;

/// <summary>
/// Reglas del evento grinch: cada día del evento se sortea un grinch entre los que más escribieron el
/// día anterior, sin repetir a nadie que ya lo haya sido en el mismo evento.
/// </summary>
public static class GrinchPolicy
{
    public const string Nickname = "GRINCH";

    public static GrinchEvento? EventoDelDia(IEnumerable<GrinchEvento> eventos, DateOnly dia) =>
        eventos.FirstOrDefault(e => e.Desde <= dia && dia <= e.Hasta);

    /// <summary>
    /// Los <paramref name="tamano"/> que más mensajes tuvieron, descartando antes a los excluidos (los que
    /// ya fueron grinch en el evento), para que el pool no se achique a medida que avanza el evento.
    /// </summary>
    public static IReadOnlyList<long> Pool(IEnumerable<UsuarioMensajes> totales, IReadOnlySet<long> excluidos, int tamano) =>
        totales
            .Where(t => t.Total > 0 && !excluidos.Contains(t.UserId))
            .OrderByDescending(t => t.Total)
            .ThenBy(t => t.UserId)
            .Take(tamano)
            .Select(t => t.UserId)
            .ToList();

    public static long? Elegir(IReadOnlyList<long> pool, Random rng) =>
        pool.Count == 0 ? null : pool[rng.Next(pool.Count)];

    public static bool SeSuperpone(GrinchEvento evento, DateOnly desde, DateOnly hasta) =>
        evento.Desde <= hasta && desde <= evento.Hasta;

    /// <summary>Devuelve el motivo por el que no se puede crear, o null si es válido.</summary>
    public static string? Validar(decimal multiplicador, DateOnly desde, DateOnly hasta, DateOnly hoy)
    {
        if (multiplicador <= 1)
            return "El multiplicador debe ser mayor a 1.";
        if (multiplicador > XpMultiplicador.Maximo)
            return $"El multiplicador no puede superar x{XpMultiplicador.Maximo:0.##}.";
        if (hasta < desde)
            return "La fecha de fin no puede ser anterior a la de inicio.";
        if (hasta < hoy)
            return "La fecha de fin ya pasó.";
        return null;
    }
}
