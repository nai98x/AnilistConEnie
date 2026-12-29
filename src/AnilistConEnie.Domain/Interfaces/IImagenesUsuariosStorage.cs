namespace AnilistConEnie.Domain.Interfaces;

/// <summary>Almacenamiento de las imágenes que suben los usuarios. Cada clave tiene un link público fijo.</summary>
public interface IImagenesUsuariosStorage
{
    Task SubirAsync(string clave, byte[] contenido, string contentType, CancellationToken cancellationToken = default);
}
