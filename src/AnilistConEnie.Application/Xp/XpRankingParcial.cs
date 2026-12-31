using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Xp;

public enum XpRangoParcial
{
    Diario,
    Semanal,
    Mensual,
    Anual
}

public static class XpRankingParcial
{
    /// <summary>
    /// Primer día del período calendario en curso: Diario = hoy, Semanal = lunes de esta semana,
    /// Mensual = 1° del mes, Anual = 1 de enero.
    /// </summary>
    public static DateOnly InicioRango(XpRangoParcial rango, DateOnly hoy) => rango switch
    {
        XpRangoParcial.Diario => hoy,
        XpRangoParcial.Semanal => hoy.AddDays(-(((int)hoy.DayOfWeek + 6) % 7)),
        XpRangoParcial.Mensual => new DateOnly(hoy.Year, hoy.Month, 1),
        _ => new DateOnly(hoy.Year, 1, 1)
    };

    /// <summary>
    /// Ranking del XP ganado en el período: total actual menos el baseline (acumulado al inicio del
    /// período; ver <see cref="XpInicial"/>). Incluye a todos, igual que el ranking Total; solo descarta
    /// deltas negativos (anomalía de datos).
    /// </summary>
    public static IReadOnlyList<XpRankEntry> Build(
        IReadOnlyList<UserXp> totales,
        IReadOnlyDictionary<long, long> baselines,
        IReadOnlyDictionary<long, long> primerosRegistros)
    {
        List<XpRankEntry> result = [];
        int rank = 0;
        foreach ((long userId, long delta) in totales
                     .Select(x => (x.UserId, Delta: x.Total - XpInicial(x.UserId, baselines, primerosRegistros)))
                     .Where(x => x.Delta >= 0)
                     .OrderByDescending(x => x.Delta))
            result.Add(new XpRankEntry(++rank, delta, (ulong)userId));

        return result;
    }

    /// <summary>
    /// XP con la que el usuario empezó el período. Sin registro a esa fecha es la de su primer registro y
    /// no 0, porque quien volvió al servidor o se cargó a posteriori ya trae XP de antes.
    /// </summary>
    public static long XpInicial(
        long userId,
        IReadOnlyDictionary<long, long> baselines,
        IReadOnlyDictionary<long, long> primerosRegistros) =>
        baselines.TryGetValue(userId, out long baseline) ? baseline : primerosRegistros.GetValueOrDefault(userId);

    /// <summary>
    /// XP ganado por día en el período: lo ganado dividido por los días transcurridos desde
    /// <paramref name="inicio"/>, contando hoy como día completo.
    /// </summary>
    public static double PromedioDiario(long ganado, DateOnly inicio, DateOnly hoy) =>
        ganado / (double)(hoy.DayNumber - inicio.DayNumber + 1);
}
