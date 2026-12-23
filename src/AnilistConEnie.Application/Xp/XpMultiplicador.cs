using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;

namespace AnilistConEnie.Application.Xp;

/// <summary>
/// Multiplicador temporal de la XP por mensaje. La XP normal del mensaje no cambia: lo que el
/// multiplicador agrega encima se acredita aparte, en la categoría "otros". Si hay varios vigentes a la
/// vez rige el mayor; no se acumulan. Los generales y el del grinch solo alcanzan a quienes llegaron a
/// <see cref="RangoMinimo"/> y tienen la antigüedad mínima en el servidor; las promociones de un usuario
/// en particular rigen para él sin esos requisitos.
/// </summary>
public static class XpMultiplicador
{
    public const decimal Maximo = 100m;

    public const RangoEnum RangoMinimo = RangoEnum.Tama;

    public static bool Corresponde(RangoEnum rango, DateTimeOffset fechaEntrada, DateTimeOffset ahora, int antiguedadMinimaMeses) =>
        rango >= RangoMinimo && fechaEntrada <= ahora.AddMonths(-antiguedadMinimaMeses);

    /// <summary>El general que rige ahora, sin contar las promociones por usuario.</summary>
    public static MultiplicadorXp? Vigente(IEnumerable<MultiplicadorXp> multiplicadores, DateTime ahoraUtc) =>
        MayorActivo(multiplicadores.Where(m => m.UserId is null), ahoraUtc);

    /// <summary>El que rige para el usuario: el mayor entre sus promociones y, si le corresponden, los generales.</summary>
    public static MultiplicadorXp? VigentePara(IEnumerable<MultiplicadorXp> multiplicadores, ulong userId, bool alcanzaGenerales, DateTime ahoraUtc) =>
        MayorActivo(multiplicadores.Where(m => m.UserId is null ? alcanzaGenerales : m.UserId == (long)userId), ahoraUtc);

    /// <summary>Un 50% de promoción es un multiplicador x1.5.</summary>
    public static decimal DesdePorcentaje(int porcentaje) => 1 + porcentaje / 100m;

    private static MultiplicadorXp? MayorActivo(IEnumerable<MultiplicadorXp> multiplicadores, DateTime ahoraUtc) =>
        multiplicadores
            .Where(m => m.Desde <= ahoraUtc && ahoraUtc < m.Hasta)
            .MaxBy(m => m.Multiplicador);

    /// <summary>El del grinch reemplaza al vigente durante su día: no se multiplican entre sí.</summary>
    public static decimal Efectivo(MultiplicadorXp? vigente, decimal? grinch) =>
        grinch ?? vigente?.Multiplicador ?? 1m;

    public static int Extra(int xpMensaje, decimal multiplicador) =>
        multiplicador <= 1 ? 0 : (int)Math.Round(xpMensaje * (multiplicador - 1), MidpointRounding.AwayFromZero);

    public static bool SeSuperpone(MultiplicadorXp multiplicador, DateTime desdeUtc, DateTime hastaUtc) =>
        multiplicador.Desde < hastaUtc && desdeUtc < multiplicador.Hasta;

    /// <summary>Devuelve el motivo por el que no se puede crear, o null si es válido.</summary>
    public static string? Validar(decimal multiplicador, DateTime desdeUtc, DateTime hastaUtc, DateTime ahoraUtc)
    {
        if (multiplicador <= 1)
            return "El multiplicador debe ser mayor a 1.";
        if (multiplicador > Maximo)
            return $"El multiplicador no puede superar x{Maximo:0.##}.";
        if (hastaUtc <= desdeUtc)
            return "La fecha de fin debe ser posterior a la de inicio.";
        if (hastaUtc <= ahoraUtc)
            return "La fecha de fin ya pasó.";
        return null;
    }
}
