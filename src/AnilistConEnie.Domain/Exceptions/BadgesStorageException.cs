namespace AnilistConEnie.Domain.Exceptions;

/// <summary>Error al consultar o subir imágenes de badges a su almacenamiento.</summary>
public class BadgesStorageException : Exception
{
    public BadgesStorageException(string message) : base(message) { }

    public BadgesStorageException(string message, Exception innerException) : base(message, innerException) { }
}
