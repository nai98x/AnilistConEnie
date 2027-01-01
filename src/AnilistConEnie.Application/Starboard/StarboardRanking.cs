using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Starboard;

public sealed record PuestoStarboard(int Puesto, ulong UsuarioId, int Estrellas, int Mensajes);

public static class StarboardRanking
{
    /// <summary>
    /// Ranking por estrellas totales. Quienes empatan comparten puesto; entre ellos va primero quien las juntó con menos mensajes.
    /// </summary>
    public static IReadOnlyList<PuestoStarboard> Build(IEnumerable<EstrellasUsuario> totales, IReadOnlySet<ulong> excluidos)
    {
        List<PuestoStarboard> ranking = [];
        foreach (EstrellasUsuario total in totales
                     .Where(x => !excluidos.Contains(x.AutorId))
                     .OrderByDescending(x => x.Estrellas).ThenBy(x => x.Mensajes).ThenBy(x => x.AutorId))
        {
            int puesto = ranking.Count > 0 && ranking[^1].Estrellas == total.Estrellas ? ranking[^1].Puesto : ranking.Count + 1;
            ranking.Add(new PuestoStarboard(puesto, total.AutorId, total.Estrellas, total.Mensajes));
        }

        return ranking;
    }
}
