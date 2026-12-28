namespace AnilistConEnie.Application.Helpers;

public static class EsperaReintento
{
    /// <summary>
    /// Espera antes de volver a probar tras el intento fallido número <paramref name="intento"/> (desde 1): se
    /// duplica en cada uno, hasta <paramref name="maxima"/>.
    /// </summary>
    public static TimeSpan Calcular(int intento, TimeSpan inicial, TimeSpan maxima) =>
        TimeSpan.FromMilliseconds(Math.Min(inicial.TotalMilliseconds * Math.Pow(2, intento - 1), maxima.TotalMilliseconds));
}
