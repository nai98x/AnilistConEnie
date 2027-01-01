using System.Text.RegularExpressions;

namespace AnilistConEnie.Application.Starboard;

public static partial class StarboardMultimedia
{
    /// <summary>
    /// Tenor manda como miniatura una captura fija; el mismo id con otro sufijo de formato devuelve el gif animado.
    /// </summary>
    public static string? GifDeTenor(string? miniatura)
    {
        Match match = MiniaturaTenor().Match(miniatura ?? string.Empty);
        return match.Success ? $"{match.Groups[1].Value}AAAAC/{match.Groups[2].Value}.gif" : null;
    }

    /// <summary>El texto no tiene nada más que links (con o sin spoiler).</summary>
    public static bool EsSoloLinks(string texto) =>
        texto.Length > 0 && QuitarLinks(texto).All(c => char.IsWhiteSpace(c) || c == '|');

    /// <summary>Links a videos o audios subidos a Discord que alguien pegó como texto.</summary>
    public static List<string> ArchivosPegados(string texto) =>
        [..ArchivoDeDiscord().Matches(texto).Select(x => x.Value).Distinct()];

    public static string QuitarLinks(string texto) => Links().Replace(texto, string.Empty);

    /// <summary>Links que Discord expande con su reproductor; tapados si el original tenía un spoiler.</summary>
    public static string Reproductor(IEnumerable<(string Url, string? Proveedor)> videos, bool conSpoiler)
    {
        string links = string.Join(" · ", videos.Select(x => $"[{x.Proveedor ?? "Video"}]({x.Url})"));
        return $"▶️ {(conSpoiler ? $"||{links}||" : links)}";
    }

    [GeneratedRegex(@"<?https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Links();

    [GeneratedRegex(@"https?://(?:cdn|media)\.discordapp\.(?:com|net)/attachments/\d+/\d+/[^\s?|)>\]]+\.(?:mp4|webm|mov|mp3|ogg|wav|m4a)(?:\?[^\s|)>\]]*)?", RegexOptions.IgnoreCase)]
    private static partial Regex ArchivoDeDiscord();

    [GeneratedRegex(@"^(https://media\d*\.tenor\.com/(?:m/)?[\w-]+)AAA[\w-]{2}/([^/?]+)\.\w+$", RegexOptions.IgnoreCase)]
    private static partial Regex MiniaturaTenor();
}
