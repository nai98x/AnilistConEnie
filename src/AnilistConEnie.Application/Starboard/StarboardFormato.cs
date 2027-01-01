using System.Globalization;
using System.Text.RegularExpressions;
using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Starboard;

public static partial class StarboardFormato
{
    public static string Encabezado(int estrellas, string link) =>
        $"{Estrellas(estrellas)} | {link}";

    public static string Estrellas(int estrellas) =>
        $"{Emoji(estrellas)} **{estrellas.ToString(CultureInfo.InvariantCulture)}**";

    /// <summary>El texto en una sola línea para los listados, sin links ni marcas que le cambien el tamaño.</summary>
    public static string Resumen(string texto, int largoMaximo)
    {
        if (texto.Length == 0 || StarboardMultimedia.EsSoloLinks(texto)) return "*(imagen, video o link)*";

        string linea = string.Join(' ', StarboardMultimedia.QuitarLinks(LinkConTexto().Replace(texto, "$1"))
            .Split('\n')
            .Select(x => MarcaDeLinea().Replace(x, string.Empty).Trim())
            .Where(x => x.Length > 0));
        return CitaMensaje.Recortar(linea, largoMaximo);
    }

    /// <summary>Une las partes del mensaje que tengan texto (contenido, embeds, encuesta), separadas por una línea en blanco.</summary>
    public static string UnirTextos(IEnumerable<string?> partes) =>
        string.Join("\n\n", partes.Where(parte => !string.IsNullOrWhiteSpace(parte)).Select(parte => parte!.Trim()));

    /// <summary>Recorta solo el texto: los <paramref name="adjuntos"/> van siempre completos al final.</summary>
    public static string Descripcion(string texto, IReadOnlyCollection<string> adjuntos, int largoMaximo)
    {
        if (adjuntos.Count == 0) return StringHelper.Recortar(texto, largoMaximo);

        string pie = string.Join('\n', adjuntos);
        return texto.Length == 0 ? pie : $"{StringHelper.Recortar(texto, largoMaximo - pie.Length - 2)}\n\n{pie}";
    }

    /// <summary>
    /// Versión sin embeds, para que Discord muestre el reproductor de los links de <paramref name="texto"/>. El
    /// <paramref name="reproductor"/> se agrega solo si esos links no quedan a la vista; null si los videos no son del texto.
    /// </summary>
    public static string SinEmbeds(string encabezado, string? respuesta, string autor, string texto, string? reproductor, int largoMaximo)
    {
        string inicio = respuesta is null ? encabezado : $"{encabezado}\n{respuesta}";
        if (reproductor is not null && StarboardMultimedia.EsSoloLinks(texto)) return $"{inicio}\n**{autor}** {reproductor}";

        inicio = $"{inicio}\n**{autor}**\n>>> ";
        if (inicio.Length + texto.Length <= largoMaximo) return $"{inicio}{texto}";

        string cierre = reproductor is null ? string.Empty : $"\n{reproductor}";

        // 2: el cierre de spoiler que puede sumar el recorte.
        return $"{inicio}{CitaMensaje.Recortar(texto, largoMaximo - inicio.Length - cierre.Length - 2)}{cierre}";
    }

    /// <summary>Una línea con el mensaje respondido, sin sus links para que Discord no los expanda.</summary>
    public static string Respuesta(string autor, string link, string texto, int largoMaximo)
    {
        string linea = string.Join(' ', StarboardMultimedia.QuitarLinks(texto).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        string inicio = $"-# Respondiendo a [{autor}]({link})";
        return linea.Length == 0 ? inicio : $"{inicio}: {CitaMensaje.Recortar(linea, largoMaximo)}";
    }

    /// <summary>
    /// Autor de un embed del starboard externo ("Replying to Nai#1234"): el nombre solo, y si es el del mensaje respondido.
    /// </summary>
    public static (string Nombre, bool EsRespondido) AutorExterno(string? autor)
    {
        string nombre = Discriminador().Replace(autor ?? string.Empty, string.Empty);
        string sinPrefijo = PrefijoRespuesta().Replace(nombre, string.Empty);
        return (sinPrefijo, sinPrefijo.Length != nombre.Length);
    }

    [GeneratedRegex(@"#\d{4}(?= 🤖$|$)")]
    private static partial Regex Discriminador();

    [GeneratedRegex(@"^\s*(?:(?:#{1,3}|-#|>{1,3}|[-*])\s+)+")]
    private static partial Regex MarcaDeLinea();

    [GeneratedRegex(@"\[([^\]]+)\]\(<?https?://[^)\s]+\)", RegexOptions.IgnoreCase)]
    private static partial Regex LinkConTexto();

    [GeneratedRegex("^(?:Replying to|Respondiendo a) ")]
    private static partial Regex PrefijoRespuesta();

    private static string Emoji(int estrellas) => estrellas switch
    {
        >= 30 => "✨",
        >= 20 => "💫",
        >= 10 => "🌟",
        _ => "⭐"
    };
}
