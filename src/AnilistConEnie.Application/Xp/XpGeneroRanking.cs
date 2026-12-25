namespace AnilistConEnie.Application.Xp;

/// <summary>XP acumulada por un género del servidor y sus usuarios con más XP.</summary>
public sealed record GeneroXp(ulong GeneroId, long Xp, IReadOnlyList<XpRankEntry> Top);

public static class XpGeneroRanking
{
    /// <summary>
    /// Agrupa un ranking de usuarios por género, de mayor a menor XP, con los <paramref name="cantidadTop"/>
    /// primeros de cada uno (con puesto relativo a su género). Se omiten los usuarios sin género o sin XP.
    /// </summary>
    public static IReadOnlyList<GeneroXp> Build(
        IReadOnlyList<XpRankEntry> ranking,
        IReadOnlyDictionary<ulong, ulong> generoPorUsuario,
        int cantidadTop) =>
        ranking
            .Where(x => x.Score > 0 && generoPorUsuario.ContainsKey(x.UserId))
            .GroupBy(x => generoPorUsuario[x.UserId])
            .Select(g => new GeneroXp(
                g.Key,
                g.Sum(x => x.Score),
                [.. g.OrderByDescending(x => x.Score).Take(cantidadTop).Select((x, i) => x with { Rank = i + 1 })]))
            .OrderByDescending(x => x.Xp)
            .ToList();
}
