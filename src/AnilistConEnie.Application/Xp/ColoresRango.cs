using AnilistConEnie.Domain.Enum;

namespace AnilistConEnie.Application.Xp;

public static class ColoresRango
{
    /// <summary>Roles de color que tiene el miembro y que piden un rango mayor al que le da su XP.</summary>
    public static IReadOnlyList<ulong> NoMerecidos(IEnumerable<ulong> rolesDelMiembro, IReadOnlyDictionary<ulong, RangoEnum> rangoPorColor, long xp)
    {
        RangoEnum rango = RangoXp.RangoActual(xp);
        return rolesDelMiembro
            .Where(id => rangoPorColor.TryGetValue(id, out RangoEnum requerido) && requerido > rango)
            .ToList();
    }
}
