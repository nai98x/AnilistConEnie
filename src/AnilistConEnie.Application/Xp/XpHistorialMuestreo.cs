using System.Globalization;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Xp;

/// <summary>
/// Muestrea el historial de XP para el chart de "/xp rank": un punto por trimestre en años anteriores,
/// uno por mes en lo que va del año (sin contar el mes en curso) y uno por semana en el mes en curso.
/// Cada punto es el primer registro de su período, salvo la semana actual, que usa el de hoy si existe.
/// Si quedan más de <c>maximo</c> puntos se conservan los más recientes.
/// </summary>
public static class XpHistorialMuestreo
{
    public static List<UserDailyXp> Muestrear(IEnumerable<UserDailyXp> historial, DateTime hoy, int maximo)
    {
        DateTime hoyDate = hoy.Date;
        DateTime primerDiaMes = new(hoyDate.Year, hoyDate.Month, 1);
        List<UserDailyXp> registros = [.. historial];

        IEnumerable<UserDailyXp> trimestrales = registros
            .Where(x => x.Date.Year < hoyDate.Year)
            .GroupBy(x => new { x.Date.Year, Trimestre = (x.Date.Month - 1) / 3 })
            .Select(g => g.MinBy(x => x.Date)!);

        IEnumerable<UserDailyXp> mensuales = registros
            .Where(x => x.Date.Year == hoyDate.Year && x.Date < primerDiaMes)
            .GroupBy(x => x.Date.Month)
            .Select(g => g.MinBy(x => x.Date)!);

        int semanaActual = SemanaDelAnio(hoyDate);
        IEnumerable<UserDailyXp> semanales = registros
            .Where(x => x.Date >= primerDiaMes)
            .GroupBy(x => SemanaDelAnio(x.Date))
            .Select(g => (g.Key == semanaActual ? g.FirstOrDefault(x => x.Date.Date == hoyDate) : null) ?? g.MinBy(x => x.Date)!);

        List<UserDailyXp> resultado = [.. trimestrales.Concat(mensuales).Concat(semanales).OrderBy(x => x.Date)];
        return resultado.Count > maximo ? resultado[^maximo..] : resultado;
    }

    private static int SemanaDelAnio(DateTime fecha) =>
        CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(fecha, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
}
