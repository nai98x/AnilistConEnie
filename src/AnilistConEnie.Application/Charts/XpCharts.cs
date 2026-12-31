using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities.Charts;

namespace AnilistConEnie.Application.Charts;

/// <summary>
/// Arma los <see cref="ChartSpec"/> de los gráficos de XP a partir de datos ya calculados. El
/// renderer (Infrastructure) decide cómo dibujar cada tipo de spec.
/// </summary>
public static class XpCharts
{
    public static BarProgressSpec ProgressBar(long total, long max) => new(total, max);

    public static DonutChartSpec Distribution(IReadOnlyList<PieSlice> slices) => new(slices);

    public static LineChartSpec History(IReadOnlyList<(long Xp, DateTime Date)> points, long min, long max) => new(
        Values: [.. points.Select(x => (double)x.Xp)],
        XLabels: [.. points.Select(x => x.Date.ToString("dd/MM/yyyy"))],
        Min: min,
        Max: max,
        Fill: true);

    /// <summary>
    /// Historial con el eje ajustado a los valores del período, para que se note la variación aunque sea
    /// chica frente a la XP total.
    /// </summary>
    public static LineChartSpec HistoryAjustado(IReadOnlyList<(long Xp, DateTime Date)> points)
    {
        long min = points.Min(x => x.Xp);
        long max = points.Max(x => x.Xp);
        long margen = Math.Max(10, (max - min) / 10);

        return History(points, Math.Max(0, min - margen), max + margen);
    }

    public static LineChartSpec PromedioMensual(IReadOnlyList<PromedioMes> meses) => new(
        Values: [.. meses.Select(x => x.XpPorDia)],
        XLabels: [.. meses.Select(x => x.Mes.ToString("MM/yyyy"))],
        Min: 0,
        Max: Math.Max(10, meses.Max(x => x.XpPorDia) * 1.1),
        Fill: true);

    public static MultiLineChartSpec TopMultiLine(IReadOnlyList<LineSeries> series, IReadOnlyList<DateTime> labelDates, long min, long max) => new(
        Series: series,
        XLabels: [.. labelDates.Select(d => $"{d.Day}/{d.Month}/{d.Year}")],
        Min: min,
        Max: max);

    public static DonutChartSpec CountryPie(IReadOnlyList<PieSlice> slices) => new(slices);

    /// <summary>
    /// Porciones del gráfico por país: "Otros" va en gris neutro y el resto toma los colores de la
    /// paleta en orden, sin saltear posiciones aunque "Otros" quede en el medio.
    /// </summary>
    public static IReadOnlyList<PieSlice> CountrySlices(IReadOnlyList<CountryXp> series, ulong otrosCountryId)
    {
        List<PieSlice> slices = [];
        int colorIndex = 0;
        foreach (CountryXp country in series)
        {
            string color = country.CountryId == otrosCountryId ? ChartColors.Otros : ChartColors.ForIndex(colorIndex++);
            slices.Add(new PieSlice(country.Name, country.Xp, color));
        }

        return slices;
    }
}
