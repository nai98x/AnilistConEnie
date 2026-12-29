namespace AnilistConEnie.Domain.Interfaces;

/// <summary>
/// Almacenamiento de las imágenes de los badges. Cada clave tiene un link público fijo, que los usuarios
/// pegan en su perfil: volver a subir una clave cambia la imagen sin cambiar el link.
/// </summary>
public interface IBadgesStorage
{
    /// <summary>
    /// Claves que empiezan con <paramref name="prefijo"/>. Una clave recién subida puede tardar hasta un
    /// minuto en aparecer.
    /// </summary>
    Task<List<string>> ListarClavesAsync(string prefijo, CancellationToken cancellationToken = default);

    Task SubirAsync(string clave, byte[] contenido, string contentType, CancellationToken cancellationToken = default);
}
