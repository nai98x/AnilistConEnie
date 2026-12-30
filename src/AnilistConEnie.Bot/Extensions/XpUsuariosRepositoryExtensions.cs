using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Extensions;

/// <summary>Seam entre la XP persistida y Discord: acota el ranking a los miembros presentes en el guild, sin bots.</summary>
public static class XpUsuariosRepositoryExtensions
{
    public static async Task<List<UserXp>> ObtenerRankingDelGuild(this IXpUsuariosRepository repository, DiscordGuild guild) =>
        (await repository.ObtenerRankingConMiembros(guild)).Ranking;

    /// <summary>
    /// Ranking del guild junto con el miembro de cada entrada, para listados paginados: quien se va del
    /// servidor mientras se pagina desaparece de <c>guild.Members</c>, pero no de acá.
    /// </summary>
    public static async Task<(List<UserXp> Ranking, Dictionary<ulong, DiscordMember> Miembros)> ObtenerRankingConMiembros(
        this IXpUsuariosRepository repository, DiscordGuild guild)
    {
        List<UserXp> ranking = [];
        Dictionary<ulong, DiscordMember> miembros = [];
        foreach (UserXp xp in await repository.ObtenerRanking())
        {
            if (!guild.Members.TryGetValue((ulong)xp.UserId, out DiscordMember? member) || member.IsBot) continue;

            ranking.Add(xp);
            miembros[member.Id] = member;
        }

        return (ranking, miembros);
    }

    /// <summary>Ranking indexado por usuario, para recorrer miembros sin una consulta por cada uno.</summary>
    public static async Task<Dictionary<ulong, UserXp>> ObtenerXpPorUsuario(this IXpUsuariosRepository repository)
    {
        List<UserXp> ranking = await repository.ObtenerRanking();
        return ranking.ToDictionary(x => (ulong)x.UserId);
    }
}
