namespace AnilistConEnie.Application.Helpers;

public static class UrlHelper
{
    public static bool EsHttp(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
