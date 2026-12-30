using AnilistConEnie.Application.Fun;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Fun;

public class SubidaImagenPolicyTests
{
    private const int MaxPorDia = 10;
    private const long UserId = 123456789012345678;

    private static readonly DateOnly Hoy = new(2026, 12, 30);
    private static readonly DateTime Ahora = new(2026, 12, 30, 15, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);

    private static SubidasImagen Subidas(DateOnly dia, int cantidad, DateTime proximaPermitida) =>
        new() { UserId = UserId, Dia = dia, Cantidad = cantidad, ProximaPermitida = proximaPermitida };

    [Fact]
    public void Evaluar_NoPreviousUploads_ReturnsPermitida()
    {
        Assert.Equal(EstadoSubida.Permitida, SubidaImagenPolicy.Evaluar(null, Ahora, Hoy, MaxPorDia));
    }

    [Theory]
    [InlineData(1, EstadoSubida.EnCooldown)]
    [InlineData(0, EstadoSubida.Permitida)]
    [InlineData(-1, EstadoSubida.Permitida)]
    public void Evaluar_NextAllowedInstant_RespectsCooldown(int segundosRestantes, EstadoSubida esperado)
    {
        SubidasImagen subidas = Subidas(Hoy, 1, Ahora.AddSeconds(segundosRestantes));

        Assert.Equal(esperado, SubidaImagenPolicy.Evaluar(subidas, Ahora, Hoy, MaxPorDia));
    }

    [Theory]
    [InlineData(9, EstadoSubida.Permitida)]
    [InlineData(10, EstadoSubida.CupoAgotado)]
    public void Evaluar_UploadsToday_RespectsDailyLimit(int cantidad, EstadoSubida esperado)
    {
        SubidasImagen subidas = Subidas(Hoy, cantidad, Ahora.AddMinutes(-5));

        Assert.Equal(esperado, SubidaImagenPolicy.Evaluar(subidas, Ahora, Hoy, MaxPorDia));
    }

    [Fact]
    public void Evaluar_LimitReachedDuringCooldown_ReturnsCupoAgotado()
    {
        SubidasImagen subidas = Subidas(Hoy, MaxPorDia, Ahora.AddSeconds(30));

        Assert.Equal(EstadoSubida.CupoAgotado, SubidaImagenPolicy.Evaluar(subidas, Ahora, Hoy, MaxPorDia));
    }

    [Fact]
    public void Evaluar_LimitReachedYesterday_ReturnsPermitida()
    {
        SubidasImagen subidas = Subidas(Hoy.AddDays(-1), MaxPorDia, Ahora.AddMinutes(-5));

        Assert.Equal(EstadoSubida.Permitida, SubidaImagenPolicy.Evaluar(subidas, Ahora, Hoy, MaxPorDia));
    }

    [Fact]
    public void Registrar_NoPreviousUploads_StartsCount()
    {
        Assert.Equal(Subidas(Hoy, 1, Ahora + Cooldown), SubidaImagenPolicy.Registrar(null, UserId, Ahora, Hoy, Cooldown));
    }

    [Fact]
    public void Registrar_SameDay_IncrementsCount()
    {
        SubidasImagen subidas = Subidas(Hoy, 3, Ahora.AddMinutes(-5));

        Assert.Equal(Subidas(Hoy, 4, Ahora + Cooldown), SubidaImagenPolicy.Registrar(subidas, UserId, Ahora, Hoy, Cooldown));
    }

    [Fact]
    public void Registrar_NewDay_RestartsCount()
    {
        SubidasImagen subidas = Subidas(Hoy.AddDays(-1), MaxPorDia, Ahora.AddMinutes(-5));

        Assert.Equal(1, SubidaImagenPolicy.Registrar(subidas, UserId, Ahora, Hoy, Cooldown).Cantidad);
    }

    [Fact]
    public void Devolver_SameDay_DecrementsCountKeepingCooldown()
    {
        SubidasImagen subidas = Subidas(Hoy, 3, Ahora + Cooldown);

        Assert.Equal(subidas with { Cantidad = 2 }, SubidaImagenPolicy.Devolver(subidas, Hoy));
    }

    [Fact]
    public void Devolver_ReservedOnPreviousDay_ReturnsUnchanged()
    {
        SubidasImagen subidas = Subidas(Hoy, 1, Ahora + Cooldown);

        Assert.Equal(subidas, SubidaImagenPolicy.Devolver(subidas, Hoy.AddDays(-1)));
    }
}
