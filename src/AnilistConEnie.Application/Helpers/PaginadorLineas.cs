namespace AnilistConEnie.Application.Helpers;

public static class PaginadorLineas
{
    /// <summary>
    /// Reparte líneas en páginas que no superan ni <paramref name="caracteresPorPagina"/> caracteres ni
    /// <paramref name="maxLineas"/> líneas. Nunca corta dentro de una línea.
    /// </summary>
    public static List<string> Paginar(IEnumerable<string> lineas, int caracteresPorPagina, int maxLineas)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(caracteresPorPagina, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLineas, 1);

        List<string> paginas = [];
        List<string> actual = [];
        int largo = 0;

        foreach (string linea in lineas)
        {
            if (actual.Count > 0 && (actual.Count >= maxLineas || largo + 1 + linea.Length > caracteresPorPagina))
            {
                paginas.Add(string.Join('\n', actual));
                actual.Clear();
                largo = 0;
            }

            largo += linea.Length + (actual.Count > 0 ? 1 : 0);
            actual.Add(linea);
        }

        if (actual.Count > 0) paginas.Add(string.Join('\n', actual));
        return paginas;
    }
}
