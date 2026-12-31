using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Xp;

/// <summary>XP promedio ganada por día en un mes. <paramref name="Mes"/> es el día 1 de ese mes.</summary>
public readonly record struct PromedioMes(DateTime Mes, double XpPorDia);

/// <summary>
/// Ritmo de ganancia de XP mes a mes. La XP al cambiar de mes se interpola entre los registros vecinos, así
/// que un hueco de varios meses en el historial se reparte en partes iguales.
/// </summary>
public static class XpPromedioMensual
{
    /// <summary>
    /// Promedio de cada mes entre el primer y el último registro. El mes de entrada y el actual cuentan solo
    /// los días transcurridos y se omiten si son menos de <paramref name="diasMinimos"/>. Un mes que perdió XP
    /// (ajustes o transferencias) queda en 0.
    /// </summary>
    public static List<PromedioMes> Calcular(IEnumerable<UserDailyXp> historial, int diasMinimos)
    {
        List<UserDailyXp> registros = [.. historial.OrderBy(x => x.Date)];
        if (registros.Count == 0) return [];

        DateTime primero = registros[0].Date;
        DateTime ultimo = registros[^1].Date;
        List<PromedioMes> promedios = [];

        for (DateTime mes = new(primero.Year, primero.Month, 1); mes < ultimo; mes = mes.AddMonths(1))
        {
            DateTime desde = mes < primero ? primero : mes;
            DateTime hasta = mes.AddMonths(1) > ultimo ? ultimo : mes.AddMonths(1);

            double dias = (hasta - desde).TotalDays;
            if (dias <= 0 || dias < diasMinimos) continue;

            double ganada = XpEn(registros, hasta) - XpEn(registros, desde);
            promedios.Add(new PromedioMes(mes, Math.Max(0, ganada / dias)));
        }

        return promedios;
    }

    private static double XpEn(List<UserDailyXp> registros, DateTime fecha)
    {
        // Con varios registros en el mismo instante vale el último.
        int indice = registros.FindLastIndex(x => x.Date <= fecha);
        UserDailyXp previo = registros[indice];
        if (previo.Date == fecha || indice == registros.Count - 1) return previo.Xp;

        UserDailyXp siguiente = registros[indice + 1];
        double avance = (fecha - previo.Date) / (siguiente.Date - previo.Date);
        return previo.Xp + (siguiente.Xp - previo.Xp) * avance;
    }
}
