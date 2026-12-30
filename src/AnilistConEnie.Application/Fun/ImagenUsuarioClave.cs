using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Fun;

/// <summary>
/// Claves con las que se guardan las imágenes de los usuarios (<c>id-del-usuario/aleatorio.png</c>) y sus links públicos.
/// </summary>
public static class ImagenUsuarioClave
{
    private const int LargoNombre = 10;

    /// <summary>Parte de la clave común a todas las imágenes de un usuario.</summary>
    public static string Prefijo(ulong userId) => $"{userId}/";

    public static string Nueva(ulong userId, string extension) => $"{Prefijo(userId)}{StringHelper.CreateString(LargoNombre)}.{extension}";

    public static string Url(string urlBase, string clave) => $"{urlBase.TrimEnd('/')}/{clave}";

    /// <summary>Clave a partir de lo que ingresó el usuario, que puede ser el link de la imagen o la clave misma.</summary>
    public static string DesdeEntrada(string urlBase, string entrada)
    {
        string limpia = entrada.Trim();
        string inicio = $"{urlBase.TrimEnd('/')}/";
        return limpia.StartsWith(inicio, StringComparison.OrdinalIgnoreCase) ? limpia[inicio.Length..] : limpia;
    }

    public static string NombreArchivo(string clave) => clave[(clave.LastIndexOf('/') + 1)..];
}
