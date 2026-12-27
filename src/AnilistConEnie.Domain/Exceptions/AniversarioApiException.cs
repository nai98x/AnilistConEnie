namespace AnilistConEnie.Domain.Exceptions;

/// <summary>Error al pedirle un enlace de acceso al sitio del aniversario.</summary>
public class AniversarioApiException : Exception
{
    public AniversarioApiException(string message) : base(message) { }

    public AniversarioApiException(string message, Exception innerException) : base(message, innerException) { }
}
