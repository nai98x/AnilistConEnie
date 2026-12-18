using AnilistConEnie.Application.Grinch;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Grinch;

public class GrinchPolicyTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 10);

    private static GrinchEvento Evento(DateOnly desde, DateOnly hasta, long id = 1) =>
        new() { Id = id, Multiplicador = 6m, Desde = desde, Hasta = hasta };

    private static UsuarioMensajes Mensajes(long userId, long total) => new() { UserId = userId, Total = total };

    [Fact]
    public void EventoDelDia_DayInsideRange_ReturnsEvent()
    {
        GrinchEvento evento = Evento(Hoy.AddDays(-3), Hoy.AddDays(3));

        Assert.Same(evento, GrinchPolicy.EventoDelDia([evento], Hoy));
    }

    [Fact]
    public void EventoDelDia_BoundaryDays_AreIncluded()
    {
        GrinchEvento evento = Evento(Hoy, Hoy.AddDays(5));

        Assert.Same(evento, GrinchPolicy.EventoDelDia([evento], Hoy));
        Assert.Same(evento, GrinchPolicy.EventoDelDia([evento], Hoy.AddDays(5)));
    }

    [Fact]
    public void EventoDelDia_DayOutsideRange_ReturnsNull()
    {
        GrinchEvento evento = Evento(Hoy.AddDays(1), Hoy.AddDays(5));

        Assert.Null(GrinchPolicy.EventoDelDia([evento], Hoy));
    }

    [Fact]
    public void Pool_MoreUsersThanSize_TakesTopByMessages()
    {
        List<UsuarioMensajes> totales = [Mensajes(1, 5), Mensajes(2, 50), Mensajes(3, 20), Mensajes(4, 30)];

        Assert.Equal([2, 4, 3], GrinchPolicy.Pool(totales, new HashSet<long>(), 3));
    }

    [Fact]
    public void Pool_ExcludedUsers_AreSkippedBeforeTakingTop()
    {
        List<UsuarioMensajes> totales = [Mensajes(1, 5), Mensajes(2, 50), Mensajes(3, 20), Mensajes(4, 30)];

        Assert.Equal([4, 3], GrinchPolicy.Pool(totales, new HashSet<long> { 2 }, 2));
    }

    [Fact]
    public void Pool_UsersWithoutMessages_AreSkipped()
    {
        List<UsuarioMensajes> totales = [Mensajes(1, 0), Mensajes(2, 3)];

        Assert.Equal([2], GrinchPolicy.Pool(totales, new HashSet<long>(), 10));
    }

    [Fact]
    public void Elegir_EmptyPool_ReturnsNull()
    {
        Assert.Null(GrinchPolicy.Elegir([], new Random(1)));
    }

    [Fact]
    public void Elegir_NonEmptyPool_ReturnsMemberOfPool()
    {
        List<long> pool = [10, 20, 30];

        long? elegido = GrinchPolicy.Elegir(pool, new Random(12345));

        Assert.NotNull(elegido);
        Assert.Contains(elegido.Value, pool);
    }

    [Fact]
    public void SeSuperpone_SharedDay_ReturnsTrue()
    {
        Assert.True(GrinchPolicy.SeSuperpone(Evento(Hoy, Hoy.AddDays(5)), Hoy.AddDays(5), Hoy.AddDays(8)));
    }

    [Fact]
    public void SeSuperpone_ConsecutiveRanges_ReturnsFalse()
    {
        Assert.False(GrinchPolicy.SeSuperpone(Evento(Hoy, Hoy.AddDays(5)), Hoy.AddDays(6), Hoy.AddDays(8)));
    }

    [Fact]
    public void Validar_SingleDayToday_ReturnsNull()
    {
        Assert.Null(GrinchPolicy.Validar(6m, Hoy, Hoy, Hoy));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(0.5)]
    [InlineData(100.5)]
    public void Validar_MultiplierOutOfRange_ReturnsError(double multiplicador)
    {
        Assert.NotNull(GrinchPolicy.Validar((decimal)multiplicador, Hoy, Hoy.AddDays(1), Hoy));
    }

    [Fact]
    public void Validar_EndBeforeStart_ReturnsError()
    {
        Assert.NotNull(GrinchPolicy.Validar(6m, Hoy.AddDays(2), Hoy.AddDays(1), Hoy));
    }

    [Fact]
    public void Validar_EndAlreadyPassed_ReturnsError()
    {
        Assert.NotNull(GrinchPolicy.Validar(6m, Hoy.AddDays(-5), Hoy.AddDays(-1), Hoy));
    }
}
