using System.Text.RegularExpressions;

namespace AnilistConEnie.Application.Helpers;

public static partial class LogRedactor
{
    private static readonly string[] NombresSensibles = ["token", "password", "contraseña", "contrasena", "clave", "secret", "key"];

    public static string RedactarValor(string nombreParametro, string? valor)
    {
        if (string.IsNullOrEmpty(valor)) return valor ?? string.Empty;

        return NombresSensibles.Any(s => nombreParametro.Contains(s, StringComparison.OrdinalIgnoreCase))
            ? "***"
            : valor;
    }

    /// <summary>
    /// Oculta el token de las URL de webhooks e interacciones de Discord: alcanza con la URL para publicar con ellas.
    /// </summary>
    public static string RedactarUrlDiscord(string url) => TokenEnUrl().Replace(url, "$1***");

    [GeneratedRegex(@"(/(?:webhooks|interactions)/[0-9]+/)[^/?#]+")]
    private static partial Regex TokenEnUrl();
}
