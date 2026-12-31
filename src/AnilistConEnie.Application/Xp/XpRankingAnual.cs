using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Xp;

public static class XpRankingAnual
{
    /// <summary>
    /// Años con historial desde el 1 de enero, del más reciente al más antiguo. El año en curso está
    /// siempre, aunque el historial haya empezado después.
    /// </summary>
    public static IReadOnlyList<int> AniosDisponibles(IReadOnlyList<XpDiarioExtremos> extremos, DateOnly hoy)
    {
        if (extremos.Count == 0) return [hoy.Year];

        DateTime primera = extremos.Min(x => x.PrimeraFecha);
        int primerAnio = primera.DayOfYear == 1 ? primera.Year : primera.Year + 1;

        List<int> anios = [hoy.Year];
        for (int anio = hoy.Year - 1; anio >= primerAnio; anio--)
            anios.Add(anio);

        return anios;
    }

    /// <summary>Último día contado del año: el 31 de diciembre, u hoy si el año está en curso.</summary>
    public static DateOnly Fin(int anio, DateOnly hoy) => anio < hoy.Year ? new DateOnly(anio, 12, 31) : hoy;

    /// <summary>
    /// Ranking del XP ganado en un año, solo con quienes ganaron algo: acumulado al cierre menos acumulado
    /// al 1 de enero (ver <see cref="XpRankingParcial.XpInicial"/>).
    /// </summary>
    public static IReadOnlyList<XpRankEntry> Build(
        IReadOnlyDictionary<long, long> cierres,
        IReadOnlyDictionary<long, long> baselines,
        IReadOnlyDictionary<long, long> primerosRegistros) =>
        [.. cierres
            .Select(x => (UserId: x.Key, Delta: x.Value - XpRankingParcial.XpInicial(x.Key, baselines, primerosRegistros)))
            .Where(x => x.Delta > 0)
            .OrderByDescending(x => x.Delta)
            .Select((x, i) => new XpRankEntry(i + 1, x.Delta, (ulong)x.UserId))];
}
