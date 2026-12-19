using System.Text.RegularExpressions;

namespace AnilistConEnie.Application.Helpers;

public static partial class ContenidoMensaje
{
    private const int LetrasMinimasPorPalabra = 2;

    /// <summary>
    /// Un mensaje que es un único token <c>&lt;...&gt;</c> (emote custom o mención sola) no cuenta como
    /// actividad: ni da XP ni suma al conteo de mensajes.
    /// </summary>
    public static bool CuentaComoActividad(string contenido) =>
        !(contenido.StartsWith('<') && contenido.EndsWith('>') && contenido.Split(' ').Length == 1);

    /// <summary>
    /// Palabras con al menos dos letras, ignorando emotes custom, menciones y shortcodes <c>:emote:</c>.
    /// </summary>
    public static int ContarPalabras(string contenido) =>
        TokensNoTextuales().Replace(contenido, " ")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Count(token => token.Count(char.IsLetter) >= LetrasMinimasPorPalabra);

    public static bool AlcanzaMinimoPalabras(string contenido, int minimoPalabras) =>
        ContarPalabras(contenido) >= minimoPalabras;

    [GeneratedRegex(@"<[^<>\s]*>|:[\w~-]+:")]
    private static partial Regex TokensNoTextuales();
}
