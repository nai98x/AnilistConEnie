namespace AnilistConEnie.Application.Helpers;

public sealed record BloqueTexto(string Encabezado, IReadOnlyList<string> Lineas);

public static class PaginadorBloques
{
    /// <summary>
    /// Reparte bloques (encabezado + líneas) en páginas de hasta <paramref name="lineasPorPagina"/> líneas,
    /// separados por una línea en blanco. Un bloque que no entra en lo que queda de la página empieza en
    /// la siguiente; si no entra ni en una página entera, se parte y sigue con el encabezado marcado
    /// como continuación.
    /// </summary>
    public static List<string> Paginar(IEnumerable<BloqueTexto> bloques, int lineasPorPagina)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lineasPorPagina, 2);

        List<string> paginas = [];
        List<string> actual = [];

        void Cerrar()
        {
            if (actual.Count == 0) return;
            paginas.Add(string.Join('\n', actual));
            actual.Clear();
        }

        foreach (BloqueTexto bloque in bloques)
        {
            int separador = actual.Count > 0 ? 1 : 0;
            if (actual.Count > 0 && actual.Count + separador + 1 + bloque.Lineas.Count > lineasPorPagina)
                Cerrar();

            if (actual.Count > 0) actual.Add(string.Empty);
            actual.Add(bloque.Encabezado);

            foreach (string linea in bloque.Lineas)
            {
                if (actual.Count >= lineasPorPagina)
                {
                    Cerrar();
                    actual.Add($"{bloque.Encabezado} (cont.)");
                }
                actual.Add(linea);
            }
        }

        Cerrar();
        return paginas;
    }
}
