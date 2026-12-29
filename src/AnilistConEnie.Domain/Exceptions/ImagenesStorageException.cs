namespace AnilistConEnie.Domain.Exceptions;

/// <summary>Error al consultar o subir imágenes a su almacenamiento.</summary>
public class ImagenesStorageException : Exception
{
    public ImagenesStorageException(string message) : base(message) { }

    public ImagenesStorageException(string message, Exception innerException) : base(message, innerException) { }
}
