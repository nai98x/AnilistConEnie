namespace AnilistConEnie.Application.Helpers;

public sealed record BloqueTexto(string Encabezado, IReadOnlyList<string> Lineas);

public static class PaginadorBloques
{
    /// <summary>
    /// Reparte bloques (encabezado + líneas) en páginas de hasta <paramref name="caracteresPorPagina"/>
    /// caracteres, separados por una línea en blanco. Cada página se llena todo lo posible: un bloque que
    /// no entra completo se parte y sigue en la siguiente con el encabezado marcado como continuación. Un
    /// encabezado nunca queda al final de una página sin al menos una de sus líneas.
    /// </summary>
    public static List<string> Paginar(IEnumerable<BloqueTexto> bloques, int caracteresPorPagina)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(caracteresPorPagina, 1);

        List<string> paginas = [];
        string actual = string.Empty;

        foreach (BloqueTexto bloque in bloques)
        {
            string inicio = string.Join('\n', bloque.Lineas.Take(1).Prepend(bloque.Encabezado));

            if (actual.Length == 0)
                actual = inicio;
            else if (actual.Length + 2 + inicio.Length <= caracteresPorPagina)
                actual += $"\n\n{inicio}";
            else
            {
                paginas.Add(actual);
                actual = inicio;
            }

            foreach (string linea in bloque.Lineas.Skip(1))
            {
                if (actual.Length + 1 + linea.Length <= caracteresPorPagina)
                    actual += $"\n{linea}";
                else
                {
                    paginas.Add(actual);
                    actual = $"{bloque.Encabezado} (cont.)\n{linea}";
                }
            }
        }

        if (actual.Length > 0) paginas.Add(actual);
        return paginas;
    }
}
