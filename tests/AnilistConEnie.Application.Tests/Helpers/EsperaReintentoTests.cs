using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class EsperaReintentoTests
{
    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(4, 40)]
    [InlineData(5, 60)]
    [InlineData(100_000, 60)]
    public void Calcular_FailedAttempts_DoublesUpToMaximum(int intento, int segundosEsperados)
    {
        TimeSpan espera = EsperaReintento.Calcular(intento, TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(1));

        Assert.Equal(TimeSpan.FromSeconds(segundosEsperados), espera);
    }
}
