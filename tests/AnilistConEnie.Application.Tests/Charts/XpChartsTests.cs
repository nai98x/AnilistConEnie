using AnilistConEnie.Application.Charts;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Domain.Entities.Charts;

namespace AnilistConEnie.Application.Tests.Charts;

public class XpChartsTests
{
    [Fact]
    public void ProgressBar_TotalAndMax_UsesBoth()
    {
        BarProgressSpec spec = XpCharts.ProgressBar(300, 1000);
        Assert.Equal(300, spec.Value);
        Assert.Equal(1000, spec.Max);
    }

    [Fact]
    public void Distribution_Slices_UsesDefaultDonutFraction()
    {
        IReadOnlyList<PieSlice> slices = [new("A", 1, "#111111")];
        DonutChartSpec spec = XpCharts.Distribution(slices);

        Assert.Equal(0.55, spec.DonutFraction);
        Assert.Same(slices, spec.Slices);
    }

    [Fact]
    public void History_Points_MapsXpAndFormatsDates()
    {
        List<(long Xp, DateTime Date)> puntos =
        [
            (100, new DateTime(2026, 1, 5)),
            (250, new DateTime(2026, 2, 10))
        ];

        LineChartSpec spec = XpCharts.History(puntos, 0, 300);

        Assert.Equal([100d, 250d], spec.Values);
        Assert.Equal(["05/01/2026", "10/02/2026"], spec.XLabels);
        Assert.Equal(0, spec.Min);
        Assert.Equal(300, spec.Max);
        Assert.True(spec.Fill);
    }

    [Fact]
    public void PromedioMensual_Months_StartsAtZeroWithMarginAbove()
    {
        LineChartSpec spec = XpCharts.PromedioMensual([new(new DateTime(2026, 1, 1), 50), new(new DateTime(2026, 2, 1), 100)]);

        Assert.Equal([50d, 100d], spec.Values);
        Assert.Equal(["01/2026", "02/2026"], spec.XLabels);
        Assert.Equal(0, spec.Min);
        Assert.Equal(110, spec.Max, 6);
        Assert.True(spec.Fill);
    }

    [Fact]
    public void PromedioMensual_AllZero_KeepsNonEmptyRange()
    {
        LineChartSpec spec = XpCharts.PromedioMensual([new(new DateTime(2026, 1, 1), 0)]);

        Assert.Equal(0, spec.Min);
        Assert.Equal(10, spec.Max);
    }

    [Fact]
    public void HistoryAjustado_Points_AddsMarginProportionalToVariation()
    {
        LineChartSpec spec = XpCharts.HistoryAjustado([(95000, new DateTime(2026, 1, 1)), (96000, new DateTime(2026, 1, 8))]);

        Assert.Equal(94900, spec.Min);
        Assert.Equal(96100, spec.Max);
    }

    [Fact]
    public void HistoryAjustado_FlatNearZero_KeepsNonEmptyRangeWithoutNegatives()
    {
        LineChartSpec spec = XpCharts.HistoryAjustado([(5, new DateTime(2026, 1, 1)), (5, new DateTime(2026, 1, 8))]);

        Assert.Equal(0, spec.Min);
        Assert.Equal(15, spec.Max);
    }

    [Fact]
    public void TopMultiLine_LabelDates_FormatsWithoutLeadingZeros()
    {
        IReadOnlyList<LineSeries> series = [new("User", [1d, 2d], "#abcdef")];
        IReadOnlyList<DateTime> fechas = [new DateTime(2026, 3, 4), new DateTime(2026, 11, 20)];

        MultiLineChartSpec spec = XpCharts.TopMultiLine(series, fechas, 0, 10);

        Assert.Same(series, spec.Series);
        Assert.Equal(["4/3/2026", "20/11/2026"], spec.XLabels);
    }

    [Fact]
    public void CountryPie_Slices_UsesDefaultDonutFraction()
    {
        IReadOnlyList<PieSlice> slices = [new("AR", 5, "#75AADB")];
        DonutChartSpec spec = XpCharts.CountryPie(slices);

        Assert.Equal(0.55, spec.DonutFraction);
        Assert.Same(slices, spec.Slices);
    }

    [Fact]
    public void CountrySlices_OtrosInMiddle_GrayForOtrosAndPaletteInOrder()
    {
        const ulong otrosId = 999;
        List<CountryXp> series =
        [
            new(1, "Argentina", 500),
            new(otrosId, "Otros", 300),
            new(2, "Chile", 100),
        ];

        IReadOnlyList<PieSlice> slices = XpCharts.CountrySlices(series, otrosId);

        Assert.Equal(["Argentina", "Otros", "Chile"], slices.Select(s => s.Label));
        Assert.Equal([500d, 300d, 100d], slices.Select(s => s.Value));
        Assert.Equal(ChartColors.ForIndex(0), slices[0].ColorHex);
        Assert.Equal(ChartColors.Otros, slices[1].ColorHex);
        Assert.Equal(ChartColors.ForIndex(1), slices[2].ColorHex);
    }
}
