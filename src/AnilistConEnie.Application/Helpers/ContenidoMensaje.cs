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

    /// <summary>
    /// Queda algo escrito al sacar links, menciones y emotes: alcanza con un <c>?</c>, pero no con un gif de
    /// Tenor o un emoji solos.
    /// </summary>
    public static bool TieneTexto(string contenido) =>
        TokensNoTextuales().Replace(Links().Replace(contenido, " "), " ")
            .Any(c => char.IsLetterOrDigit(c) || char.IsPunctuation(c) || (char.IsAscii(c) && char.IsSymbol(c)));

    [GeneratedRegex(@"<?https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Links();

    [GeneratedRegex(@"<[^<>\s]*>|:[\w~-]+:")]
    private static partial Regex TokensNoTextuales();
}
