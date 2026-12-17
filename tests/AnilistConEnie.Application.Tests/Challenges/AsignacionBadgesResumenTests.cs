using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Challenges;

public class AsignacionBadgesResumenTests
{
    private static AsignacionBadgesChallenge A(string nombre, int badges, int asignados = 0) =>
        new() { Nombre = nombre, Badges = badges, Usuarios = 5, Asignados = asignados };

    [Fact]
    public void De_MixedResults_GroupsByBadgeCount()
    {
        AsignacionBadgesResumen resumen = AsignacionBadgesResumen.De([A("uno", 1, 3), A("varios", 3), A("ninguno", 0), A("otro uno", 1, 2)]);

        Assert.Equal(["uno", "otro uno"], resumen.UnBadge.Select(x => x.Nombre));
        Assert.Equal(["varios"], resumen.VariosBadges.Select(x => x.Nombre));
        Assert.Equal(["ninguno"], resumen.SinBadges.Select(x => x.Nombre));
    }

    [Fact]
    public void TotalAsignados_SingleBadgeChallenges_SumsTheirAssignments()
    {
        Assert.Equal(5, AsignacionBadgesResumen.De([A("uno", 1, 3), A("otro", 1, 2), A("varios", 2)]).TotalAsignados);
    }

    [Fact]
    public void De_NoResults_ReturnsEmptyGroups()
    {
        AsignacionBadgesResumen resumen = AsignacionBadgesResumen.De([]);

        Assert.Empty(resumen.UnBadge);
        Assert.Empty(resumen.VariosBadges);
        Assert.Empty(resumen.SinBadges);
        Assert.Equal(0, resumen.TotalAsignados);
    }
}
