using System.Globalization;
using System.Text;

namespace AnilistConEnie.Application.Challenges;

/// <summary>
/// Claves con las que se guardan las imágenes de los badges (<c>nombre-del-challenge_1.png</c>) y sus links públicos.
/// </summary>
public static class BadgeClave
{
    private const int LargoMaximoNombre = 60;
    private const string NombrePorDefecto = "challenge";

    /// <summary>
    /// Parte de la clave común a todos los badges de un challenge: su nombre en minúsculas, sin acentos y con
    /// guiones en lugar de cualquier otro carácter, seguido de un guion bajo.
    /// </summary>
    public static string Prefijo(string nombreChallenge)
    {
        StringBuilder nombre = new();
        foreach (char c in nombreChallenge.Normalize(NormalizationForm.FormD))
        {
            if (nombre.Length >= LargoMaximoNombre) break;
            if (char.IsAsciiLetterOrDigit(c))
                nombre.Append(char.ToLowerInvariant(c));
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && nombre.Length > 0 && nombre[^1] != '-')
                nombre.Append('-');
        }

        string limpio = nombre.ToString().Trim('-');
        return $"{(limpio.Length == 0 ? NombrePorDefecto : limpio)}_";
    }

    /// <summary>
    /// Clave para un badge nuevo: el número siguiente al más alto de las <paramref name="usadas"/> con ese prefijo,
    /// sin importar su extensión. No rellena huecos: el link de un badge quitado puede seguir en algún perfil.
    /// </summary>
    public static string Nueva(string prefijo, string extension, IEnumerable<string> usadas)
    {
        int ultimo = usadas
            .Where(x => x.StartsWith(prefijo, StringComparison.Ordinal))
            .Select(x => x[prefijo.Length..].Split('.')[0])
            .Select(x => int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return string.Create(CultureInfo.InvariantCulture, $"{prefijo}{ultimo + 1}.{extension}");
    }

    public static string Url(string urlBase, string clave) => $"{urlBase.TrimEnd('/')}/{clave}";

    /// <summary>
    /// Clave de un badge a partir de su link, o null si la imagen está alojada en otro lado.
    /// </summary>
    public static string? DesdeUrl(string urlBase, string? url)
    {
        string inicio = $"{urlBase.TrimEnd('/')}/";
        return url is not null && url.Length > inicio.Length && url.StartsWith(inicio, StringComparison.OrdinalIgnoreCase)
            ? url[inicio.Length..]
            : null;
    }
}
