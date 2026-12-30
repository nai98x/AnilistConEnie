using System.Collections.Concurrent;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces;

namespace AnilistConEnie.Application.Fun;

/// <summary>
/// Imágenes de cada usuario. El listado se recuerda unos minutos: el almacenamiento tarda en reflejar los cambios y
/// limita los listados por día, y el autocompletado pide uno por cada tecla.
/// </summary>
public sealed class ImagenesUsuarioService(IImagenesUsuariosStorage storage)
{
    // Se cuenta desde el último cambio, así que tiene que superar lo que tarda el almacenamiento en reflejarlo.
    private static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<ulong, Listado> _listados = new();

    /// <summary>Imágenes del usuario, de la más nueva a la más vieja.</summary>
    public async Task<IReadOnlyList<ImagenGuardada>> ListarAsync(ulong userId, CancellationToken cancellationToken = default)
    {
        Listado listado = _listados.GetOrAdd(userId, _ => new Listado());
        await listado.Semaforo.WaitAsync(cancellationToken);
        try
        {
            return await ObtenerAsync(listado, userId, cancellationToken);
        }
        finally
        {
            listado.Semaforo.Release();
        }
    }

    public Task SubirAsync(ulong userId, string clave, byte[] contenido, string contentType) =>
        CambiarAsync(
            userId,
            () => storage.SubirAsync(clave, contenido, contentType),
            imagenes => [new ImagenGuardada(clave, DateTimeOffset.UtcNow), .. imagenes.Where(x => x.Clave != clave)]);

    public Task EliminarAsync(ulong userId, string clave) =>
        CambiarAsync(
            userId,
            () => storage.EliminarAsync(clave),
            imagenes => [.. imagenes.Where(x => x.Clave != clave)]);

    private async Task CambiarAsync(ulong userId, Func<Task> cambiar, Func<IReadOnlyList<ImagenGuardada>, IReadOnlyList<ImagenGuardada>> aplicar)
    {
        Listado listado = _listados.GetOrAdd(userId, _ => new Listado());
        await listado.Semaforo.WaitAsync();
        try
        {
            await cambiar();
            try
            {
                listado.Guardar(aplicar(await ObtenerAsync(listado, userId, CancellationToken.None)), Vigencia);
            }
            catch (ImagenesStorageException)
            {
                // El cambio ya se hizo: que falle el listado no lo invalida.
            }
        }
        finally
        {
            listado.Semaforo.Release();
        }
    }

    private async Task<IReadOnlyList<ImagenGuardada>> ObtenerAsync(Listado listado, ulong userId, CancellationToken cancellationToken)
    {
        if (listado.Imagenes is { } vigentes && DateTime.UtcNow < listado.VenceUtc) return vigentes;

        List<ImagenGuardada> imagenes = await storage.ListarAsync(ImagenUsuarioClave.Prefijo(userId), cancellationToken);
        return listado.Guardar([.. imagenes.OrderByDescending(x => x.SubidaEl)], Vigencia);
    }

    private sealed class Listado
    {
        public SemaphoreSlim Semaforo { get; } = new(1, 1);

        public IReadOnlyList<ImagenGuardada>? Imagenes { get; private set; }

        public DateTime VenceUtc { get; private set; }

        public IReadOnlyList<ImagenGuardada> Guardar(IReadOnlyList<ImagenGuardada> imagenes, TimeSpan vigencia)
        {
            VenceUtc = DateTime.UtcNow + vigencia;
            return Imagenes = imagenes;
        }
    }
}
