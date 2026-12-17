using AnilistConEnie.Application.Anilist;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Challenges;

public sealed record GrupoCategoria(string Categoria, List<Challenge> Challenges);

public static class ChallengeListado
{
    public const string SinCategoria = "Sin categoría";

    /// <summary>
    /// Agrupa los challenges por categoría, en el orden de las categorías. Dentro de cada una van por
    /// fecha del post (el id de actividad de AniList es creciente), o primero por vencimiento si
    /// <paramref name="porVencimiento"/>. Los de una categoría desconocida van al final.
    /// </summary>
    public static List<GrupoCategoria> PorCategoria(
        IEnumerable<Challenge> challenges, IEnumerable<ChallengeCategoria> categorias, bool porVencimiento = false)
    {
        List<GrupoCategoria> grupos = [];
        foreach ((string categoria, Challenge challenge) in EnOrden(challenges, c => c, categorias, porVencimiento))
        {
            if (grupos.Count == 0 || grupos[^1].Categoria != categoria)
                grupos.Add(new GrupoCategoria(categoria, []));
            grupos[^1].Challenges.Add(challenge);
        }
        return grupos;
    }

    /// <summary>
    /// Los elementos con el nombre de la categoría de su challenge, en el mismo orden que <see cref="PorCategoria"/>.
    /// </summary>
    public static List<(string Categoria, T Item)> EnOrden<T>(
        IEnumerable<T> items, Func<T, Challenge> challenge, IEnumerable<ChallengeCategoria> categorias, bool porVencimiento = false)
    {
        (List<ChallengeCategoria> ordenadas, Dictionary<long, int> posicion) = OrdenCategorias(categorias);
        int Posicion(T item) => posicion.TryGetValue(challenge(item).CategoriaId, out int i) ? i : int.MaxValue;
        string Nombre(T item) => Posicion(item) is var p && p != int.MaxValue ? ordenadas[p].Nombre : SinCategoria;

        IOrderedEnumerable<T> orden = items.OrderBy(Posicion);
        if (porVencimiento) orden = orden.ThenBy(x => challenge(x).Vencimiento ?? DateTime.MaxValue);

        return [.. orden
            .ThenBy(x => OrdenPost(challenge(x).Link))
            .ThenBy(x => challenge(x).Nombre, StringComparer.OrdinalIgnoreCase)
            .Select(x => (Nombre(x), x))];
    }

    /// <summary>
    /// Clave para ordenar por fecha del post: el id de actividad de AniList es creciente. Los links sin id van al final.
    /// </summary>
    public static int OrdenPost(string link) => AnilistActivityUrl.TryGetActivityId(link, out int id) ? id : int.MaxValue;

    /// <summary>
    /// Posición de cada categoría (por <see cref="ChallengeCategoria.Orden"/> y nombre) y las categorías en ese orden.
    /// </summary>
    public static (List<ChallengeCategoria> Ordenadas, Dictionary<long, int> Posicion) OrdenCategorias(IEnumerable<ChallengeCategoria> categorias)
    {
        List<ChallengeCategoria> ordenadas = [.. categorias.OrderBy(c => c.Orden).ThenBy(c => c.Nombre, StringComparer.OrdinalIgnoreCase)];
        return (ordenadas, ordenadas.Select((c, i) => (c.Id, i)).ToDictionary(x => x.Id, x => x.i));
    }
}
