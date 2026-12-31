using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Xp;

public static class XpRankingAnual
{
    /// <summary>Desde esta fecha hay un registro por día; lo anterior son capturas sueltas de Tatsu.</summary>
    private static readonly DateOnly InicioHistorialDiario = new(2024, 6, 10);

    /// <summary>
    /// Años con historial desde el 1 de enero, del más reciente al más antiguo. El año en curso y el de
    /// <paramref name="creacionServidor"/> están aunque el historial haya empezado después.
    /// </summary>
    public static IReadOnlyList<int> AniosDisponibles(IReadOnlyList<XpDiarioExtremos> extremos, DateOnly creacionServidor, DateOnly hoy)
    {
        if (extremos.Count == 0) return [hoy.Year];

        DateTime primera = extremos.Min(x => x.PrimeraFecha);
        int primerAnio = primera.DayOfYear == 1 || primera.Year == creacionServidor.Year ? primera.Year : primera.Year + 1;

        List<int> anios = [hoy.Year];
        for (int anio = hoy.Year - 1; anio >= primerAnio; anio--)
            anios.Add(anio);

        return anios;
    }

    /// <summary>Primer día contado del año: el 1 de enero, o el día en que se creó el servidor si fue ese año.</summary>
    public static DateOnly Inicio(int anio, DateOnly creacionServidor) =>
        anio == creacionServidor.Year ? creacionServidor : new DateOnly(anio, 1, 1);

    /// <summary>Último día contado del año: el 31 de diciembre, u hoy si el año está en curso.</summary>
    public static DateOnly Fin(int anio, DateOnly hoy) => anio < hoy.Year ? new DateOnly(anio, 12, 31) : hoy;

    /// <summary>Si el año empezó antes del historial diario: puede faltar gente sin capturas que sirvan.</summary>
    public static bool TieneDatosParciales(int anio) => new DateOnly(anio, 1, 1) < InicioHistorialDiario;

    /// <summary>
    /// XP acumulada al inicio de <paramref name="fecha"/>, o <c>null</c> si no se puede saber. Un registro
    /// previo del historial diario vale siempre (sin registros posteriores no hubo actividad); una captura
    /// suelta, solo si está a <paramref name="toleranciaDias"/> días o menos, o si la siguiente tiene la misma XP.
    /// </summary>
    public static long? AcumuladoA(DateOnly fecha, XpDiarioVecinos vecinos, int toleranciaDias)
    {
        DateTime dia = fecha.ToDateTime(TimeOnly.MinValue);
        if (vecinos.FechaPrevia >= InicioHistorialDiario.ToDateTime(TimeOnly.MinValue)) return vecinos.XpPrevia;
        if (vecinos.XpPrevia is not null && vecinos.XpPrevia == vecinos.XpSiguiente) return vecinos.XpPrevia;

        double distanciaPrevia = (dia - vecinos.FechaPrevia)?.TotalDays ?? double.MaxValue;
        double distanciaSiguiente = (vecinos.FechaSiguiente - dia)?.TotalDays ?? double.MaxValue;
        if (Math.Min(distanciaPrevia, distanciaSiguiente) > toleranciaDias) return null;

        return distanciaPrevia <= distanciaSiguiente ? vecinos.XpPrevia : vecinos.XpSiguiente;
    }

    /// <summary>XP acumulada de cada usuario al inicio de <paramref name="fecha"/>, sin los que no se puede saber.</summary>
    public static Dictionary<long, long> Acumulados(DateOnly fecha, IReadOnlyList<XpDiarioVecinos> vecinos, int toleranciaDias) =>
        vecinos
            .Select(x => (x.UserId, Xp: AcumuladoA(fecha, x, toleranciaDias)))
            .Where(x => x.Xp is not null)
            .ToDictionary(x => x.UserId, x => x.Xp!.Value);

    /// <summary>
    /// Ranking del XP ganado en un año, solo con quienes ganaron algo: acumulado al cierre menos acumulado
    /// al 1 de enero. Quien no tenía registros a esa fecha cuenta desde el primero; quien los tenía pero sin
    /// ninguno que sirva queda afuera, porque se le sumaría XP de otro año. En el año en que se creó el
    /// servidor todos parten de cero.
    /// </summary>
    public static IReadOnlyList<XpRankEntry> Build(
        int anio,
        DateOnly creacionServidor,
        IReadOnlyDictionary<long, long> cierres,
        IReadOnlyList<XpDiarioVecinos> vecinosInicio,
        int toleranciaDias)
    {
        DateOnly inicio = new(anio, 1, 1);
        Dictionary<long, long?> iniciales = anio == creacionServidor.Year
            ? []
            : vecinosInicio.ToDictionary(
                x => x.UserId,
                x => AcumuladoA(inicio, x, toleranciaDias) ?? (x.FechaPrevia is null ? x.XpSiguiente : null));

        return [.. cierres
            .Select(x => (UserId: x.Key, Delta: x.Value - (iniciales.TryGetValue(x.Key, out long? inicial) ? inicial : 0)))
            .Where(x => x.Delta > 0)
            .OrderByDescending(x => x.Delta)
            .Select((x, i) => new XpRankEntry(i + 1, x.Delta!.Value, (ulong)x.UserId))];
    }
}
