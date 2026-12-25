using System.Globalization;
using System.Text.RegularExpressions;

namespace AnilistConEnie.Application.Helpers;

public static partial class MensajeDiscordUrl
{
    public static bool TryParse(string? url, out ulong guildId, out ulong canalId, out ulong mensajeId)
    {
        guildId = canalId = mensajeId = 0;

        Match match = Patron().Match(url?.Trim() ?? string.Empty);
        return match.Success
               && ulong.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out guildId)
               && ulong.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out canalId)
               && ulong.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out mensajeId);
    }

    [GeneratedRegex(@"^https?://(?:(?:ptb|canary)\.)?discord(?:app)?\.com/channels/([0-9]+)/([0-9]+)/([0-9]+)/?$", RegexOptions.IgnoreCase)]
    private static partial Regex Patron();
}
