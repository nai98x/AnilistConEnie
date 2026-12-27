namespace AnilistConEnie.Application.Aniversario;

public static class EnlaceAniversario
{
    private const string PrefijoLogin = "#login=";

    public static bool EsValido(Uri sitio, string? enlace) =>
        Uri.TryCreate(enlace, UriKind.Absolute, out Uri? uri)
        && uri.Scheme == sitio.Scheme
        && uri.Host == sitio.Host
        && uri.Port == sitio.Port
        && uri.UserInfo.Length == 0
        && uri.PathAndQuery == "/"
        && uri.Fragment.StartsWith(PrefijoLogin, StringComparison.Ordinal)
        && uri.Fragment.Length > PrefijoLogin.Length;
}
