using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Challenges;

public class ChallengeProgresoTests
{
    private static Challenge Ch(string nombre, bool disponible = true, int max = 1) =>
        new() { Nombre = nombre, Disponible = disponible, MaxCompletados = max };

    private static UsuarioChallenge Hecho(Challenge challenge, int veces) =>
        new() { UserId = 1, Challenge = challenge, Completados = veces };

    [Fact]
    public void NoCompletados_NothingCompleted_ReturnsAll()
    {
        List<Challenge> todos = [Ch("a"), Ch("b")];

        Assert.Equal(["a", "b"], ChallengeProgreso.NoCompletados(todos, []).Select(x => x.Nombre));
    }

    [Fact]
    public void NoCompletados_CompletedMaxTimes_ExcludesIt()
    {
        Challenge a = Ch("a");
        List<Challenge> todos = [a, Ch("b")];

        Assert.Equal(["b"], ChallengeProgreso.NoCompletados(todos, [Hecho(a, 1)]).Select(x => x.Nombre));
    }

    [Fact]
    public void NoCompletados_RepeatableBelowMax_KeepsIt()
    {
        Challenge a = Ch("a", max: 3);

        Assert.Equal(["a"], ChallengeProgreso.NoCompletados([a], [Hecho(a, 2)]).Select(x => x.Nombre));
    }

    [Fact]
    public void NoCompletados_UsesCurrentMaxOverStoredOne_ExcludesWhenReached()
    {
        Challenge actual = Ch("a", max: 2);
        Challenge guardado = Ch("a", max: 5);

        Assert.Empty(ChallengeProgreso.NoCompletados([actual], [Hecho(guardado, 2)]));
    }

    [Fact]
    public void SinPost_ExcludesInProgress_SplitsByAvailability()
    {
        List<Challenge> noCompletados = [Ch("a"), Ch("b"), Ch("c", disponible: false), Ch("d", disponible: false)];
        List<Challenge> enCurso = [Ch("b"), Ch("d", disponible: false)];

        (List<Challenge> disponibles, List<Challenge> noDisponibles) = ChallengeProgreso.SinPost(noCompletados, enCurso);

        Assert.Equal(["a"], disponibles.Select(x => x.Nombre));
        Assert.Equal(["c"], noDisponibles.Select(x => x.Nombre));
    }

    [Fact]
    public void SinPost_AllInProgress_ReturnsEmpty()
    {
        List<Challenge> noCompletados = [Ch("a")];

        (List<Challenge> disponibles, List<Challenge> noDisponibles) = ChallengeProgreso.SinPost(noCompletados, [Ch("a")]);

        Assert.Empty(disponibles);
        Assert.Empty(noDisponibles);
    }

    [Fact]
    public void Pendientes_ExcludesThoseWhoReachedMax()
    {
        List<UsuarioAnilist> participantes = [new() { UserId = 1 }, new() { UserId = 2 }, new() { UserId = 3 }];
        List<ChallengeCompletado> completaron = [new() { UserId = 1, Completados = 2 }, new() { UserId = 2, Completados = 1 }];

        List<UsuarioAnilist> pendientes = ChallengeProgreso.Pendientes(participantes, completaron, maxCompletados: 2);

        Assert.Equal([2L, 3L], pendientes.Select(x => x.UserId));
    }

    [Fact]
    public void Pendientes_NoneCompleted_ReturnsAllParticipants()
    {
        List<UsuarioAnilist> participantes = [new() { UserId = 1 }];

        Assert.Single(ChallengeProgreso.Pendientes(participantes, [], maxCompletados: 1));
    }
}
