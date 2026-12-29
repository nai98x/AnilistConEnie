using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Fun;

/// <summary>
/// Claves con las que se guardan las imágenes de los usuarios (<c>id-del-usuario/aleatorio.png</c>) y sus links públicos.
/// </summary>
public static class ImagenUsuarioClave
{
    private const int LargoNombre = 10;

    public static string Nueva(ulong userId, string extension) => $"{userId}/{StringHelper.CreateString(LargoNombre)}.{extension}";

    public static string Url(string urlBase, string clave) => $"{urlBase.TrimEnd('/')}/{clave}";
}
