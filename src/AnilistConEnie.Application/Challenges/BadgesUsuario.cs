using System.Text;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Challenges;

public sealed record GrupoBadges(string Categoria, List<UsuarioBadge> Badges);

public static class BadgesUsuario
{
    public const int AnchoPredeterminado = 125;

    /// <summary>Anchos en píxeles entre los que se puede elegir para el código de AniList.</summary>
    public static readonly IReadOnlyList<int> Anchos = [50, 100, AnchoPredeterminado, 150, 200];

    /// <summary>
    /// Agrupa los badges por categoría, en el orden de las categorías; dentro de cada una, por fecha del post
    /// del challenge y por posición del badge en su challenge. Los de una categoría desconocida van al final.
    /// </summary>
    public static List<GrupoBadges> PorCategoria(IEnumerable<UsuarioBadge> badges, IEnumerable<ChallengeCategoria> categorias)
    {
        (List<ChallengeCategoria> ordenadas, Dictionary<long, int> posicion) = ChallengeListado.OrdenCategorias(categorias);

        return [.. badges
            .GroupBy(b => posicion.TryGetValue(b.CategoriaId, out int i) ? i : int.MaxValue)
            .OrderBy(g => g.Key)
            .Select(g => new GrupoBadges(
                g.Key == int.MaxValue ? ChallengeListado.SinCategoria : ordenadas[g.Key].Nombre,
                [.. g.OrderBy(b => ChallengeListado.OrdenPost(b.Link))
                     .ThenBy(b => b.Challenge, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(b => b.Numero)]))];
    }

    /// <summary>
    /// Imagen que representa a cada challenge (por nombre): el primer badge que el usuario tiene asignado de
    /// ese challenge o, si no tiene ninguno, el primer badge del challenge.
    /// </summary>
    public static Dictionary<string, string> MiniaturaPorChallenge(
        IEnumerable<UsuarioBadge> delUsuario, IEnumerable<ChallengeBadgePrincipal> principales)
    {
        Dictionary<string, string> miniaturas = principales
            .GroupBy(p => p.Challenge)
            .ToDictionary(g => g.Key, g => g.First().Url);

        foreach (IGrouping<string, UsuarioBadge> propios in delUsuario.GroupBy(b => b.Challenge))
            miniaturas[propios.Key] = propios.MinBy(b => b.Numero)!.Url;

        return miniaturas;
    }

    /// <summary>
    /// Imagen del badge, de <paramref name="ancho"/> píxeles, en markdown de AniList.
    /// </summary>
    public static string CodigoAnilist(string url, int ancho = AnchoPredeterminado) => $"img{ancho}({url})";

    /// <summary>
    /// Texto para pegar en AniList, centrado (<c>~~~</c>): cada categoría como título
    /// <c># &lt;a&gt;__Nombre__&lt;/a&gt;</c> y debajo sus badges separados por un espacio dentro de un spoiler
    /// (<c>~!…!~</c>), con una línea en blanco entre categorías. Se reparte en páginas de hasta
    /// <paramref name="maxCaracteres"/> que son tramos de un mismo texto, para pegar seguidas: el centrado se abre
    /// en la primera y se cierra en la última. Una categoría que no entra en lo que queda empieza en la página
    /// siguiente, y si no entra ni en una página entera se parte entre badges, sin repetir el título ni cerrar
    /// el spoiler hasta su último badge.
    /// </summary>
    public static List<string> PaginasCodigo(IEnumerable<GrupoBadges> grupos, int maxCaracteres, int ancho = AnchoPredeterminado)
    {
        const string AperturaCentrado = "~~~\n";
        const string CierreCentrado = "\n~~~";
        const string AperturaSpoiler = "~!";
        const string CierreSpoiler = "!~";
        int disponible = maxCaracteres - AperturaCentrado.Length - CierreCentrado.Length;

        List<string> paginas = [];
        StringBuilder actual = new();

        void Cerrar()
        {
            if (actual.Length == 0) return;
            paginas.Add(actual.ToString());
            actual.Clear();
        }

        foreach (GrupoBadges grupo in grupos)
        {
            string titulo = $"# <a>__{grupo.Categoria}__</a>\n";
            List<string> codigos = [.. grupo.Badges.Select(b => CodigoAnilist(b.Url, ancho))];
            string bloque = $"{titulo}{AperturaSpoiler}{string.Join(' ', codigos)}{CierreSpoiler}";
            string separador = actual.Length > 0 ? "\n\n" : string.Empty;

            if (actual.Length + separador.Length + bloque.Length <= disponible)
            {
                actual.Append(separador).Append(bloque);
                continue;
            }

            Cerrar();
            if (bloque.Length <= disponible)
            {
                actual.Append(bloque);
                continue;
            }

            string prefijo = titulo + AperturaSpoiler;
            List<string> tramo = [];
            int largo = prefijo.Length + CierreSpoiler.Length;
            foreach (string codigo in codigos)
            {
                int extra = (tramo.Count > 0 ? 1 : 0) + codigo.Length;
                if (tramo.Count > 0 && largo + extra > disponible)
                {
                    actual.Append(prefijo).AppendJoin(' ', tramo);
                    Cerrar();
                    prefijo = string.Empty;
                    tramo = [];
                    largo = CierreSpoiler.Length;
                    extra = codigo.Length;
                }
                tramo.Add(codigo);
                largo += extra;
            }
            actual.Append(prefijo).AppendJoin(' ', tramo).Append(CierreSpoiler);
        }

        Cerrar();
        if (paginas.Count == 0) return paginas;

        paginas[0] = AperturaCentrado + paginas[0];
        paginas[^1] += CierreCentrado;
        return paginas;
    }
}
