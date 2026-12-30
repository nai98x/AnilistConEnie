using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces;

/// <summary>Almacenamiento de las imágenes que suben los usuarios. Cada clave tiene un link público fijo.</summary>
public interface IImagenesUsuariosStorage
{
    /// <summary>
    /// Imágenes cuya clave empieza con <paramref name="prefijo"/>. Una subida o eliminación puede tardar hasta un
    /// minuto en reflejarse.
    /// </summary>
    Task<List<ImagenGuardada>> ListarAsync(string prefijo, CancellationToken cancellationToken = default);

    Task SubirAsync(string clave, byte[] contenido, string contentType, CancellationToken cancellationToken = default);

    Task EliminarAsync(string clave, CancellationToken cancellationToken = default);
}
