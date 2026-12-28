namespace AnilistConEnie.Application.Membership;

/// <summary>
/// Cálculo de aniversarios de un miembro en el servidor a partir de su fecha de entrada.
/// </summary>
public static class AniversarioCalculator
{
    /// <summary>
    /// ¿La fecha de entrada cae en un aniversario (mismo día y hora actual) en este momento? Se consideran
    /// los aniversarios desde hace 1 año hasta la antigüedad del servidor. Quien entró un 29/2 cumple el 28/2
    /// en los años no bisiestos.
    /// </summary>
    public static bool EsAniversarioAhora(DateTimeOffset fechaEntrada, DateTime now, int guildCreationYear)
    {
        int years = now.Year - fechaEntrada.Year;
        int yearsGuildExists = now.Year - guildCreationYear;

        return years >= 1 && years <= yearsGuildExists
            && fechaEntrada.AddYears(years).Date == now.Date
            && fechaEntrada.Hour == now.Hour;
    }

    /// <summary>Años cumplidos en el servidor a la fecha indicada.</summary>
    public static int AniosEnServidor(DateTimeOffset fechaEntrada, DateTime now)
    {
        int years = now.Year - fechaEntrada.Year;

        if (fechaEntrada.AddYears(years).Date > now.Date)
            years--;

        return years;
    }
}
