namespace AnilistConEnie.Application.Membership;

/// <summary>
/// Fundadores del servidor: los miembros que entraron dentro de las primeras 24 horas desde su creación.
/// </summary>
public static class FundadorCalculator
{
    public static readonly TimeSpan VentanaFundacion = TimeSpan.FromHours(24);

    public static bool EsFundador(DateTimeOffset fechaEntrada, DateTimeOffset creacionServidor) =>
        fechaEntrada >= creacionServidor && fechaEntrada < creacionServidor + VentanaFundacion;
}
