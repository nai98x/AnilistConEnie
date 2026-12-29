using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace AnilistConEnie.Bot.Services;

/// <summary>Resultado de publicar los badges de un borrador; <c>Error</c> es null si se publicaron todos.</summary>
public sealed record ResultadoPublicarBadges(ChallengeBorrador Borrador, string? Error);

/// <summary>
/// Sube a su almacenamiento definitivo las imágenes adjuntadas en el editor de challenges y les asigna su link fijo.
/// </summary>
public class BadgesPublicador(
    IBadgesStorage storage, IHttpClientFactory httpClientFactory, BadgesSettings settings, ILogger<BadgesPublicador> logger)
{
    /// <summary>
    /// Publica las imágenes pendientes de <paramref name="borrador"/>. Un badge que ya tiene link propio lo
    /// conserva; a los demás se les asigna uno nuevo. Si algo falla, el borrador devuelto conserva lo que se
    /// alcanzó a publicar, para que reintentar no lo duplique.
    /// </summary>
    public async Task<ResultadoPublicarBadges> PublicarAsync(ChallengeBorrador borrador)
    {
        List<BadgeBorrador> badges = [.. borrador.Badges];
        List<int> pendientes = [.. Enumerable.Range(0, badges.Count).Where(i => badges[i].ImagenNueva is not null)];
        if (pendientes.Count == 0) return new ResultadoPublicarBadges(borrador, null);

        try
        {
            Dictionary<int, (byte[] Bytes, FormatoImagen Formato)> imagenes = [];
            foreach (int i in pendientes)
            {
                byte[] bytes = await DescargarAsync(badges[i].ImagenNueva!);
                if (ImageHelper.ObtenerFormato(bytes) is not { } formato || !ChallengeEditor.EsFormatoPermitido(formato.ContentType))
                    return new ResultadoPublicarBadges(borrador, $"el archivo del {ChallengeBadges.Etiqueta(i)} no es una imagen PNG, JPG, GIF o WebP válida.");
                imagenes[i] = (bytes, formato);
            }

            string prefijo = BadgeClave.Prefijo(borrador.Nombre);
            List<string> usadas = await storage.ListarClavesAsync(prefijo);
            usadas.AddRange(badges.Select(x => BadgeClave.DesdeUrl(settings.UrlBase, x.Url)).OfType<string>());

            foreach ((int i, (byte[] bytes, FormatoImagen formato)) in imagenes)
            {
                string clave = BadgeClave.DesdeUrl(settings.UrlBase, badges[i].Url) ?? BadgeClave.Nueva(prefijo, formato.Extension, usadas);
                await storage.SubirAsync(clave, bytes, formato.ContentType);
                usadas.Add(clave);
                badges[i] = badges[i] with { Url = BadgeClave.Url(settings.UrlBase, clave), ImagenNueva = null };
            }

            return new ResultadoPublicarBadges(borrador with { Badges = badges }, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Challenges: no se pudieron subir las imágenes de los badges de {Challenge}", borrador.Nombre);
            return new ResultadoPublicarBadges(borrador with { Badges = badges }, "no se pudieron subir las imágenes. Prueba de nuevo en unos minutos.");
        }
    }

    private async Task<byte[]> DescargarAsync(string url)
    {
        HttpClient client = httpClientFactory.CreateClient();
        client.MaxResponseContentBufferSize = settings.MaxTamanoBytes;
        return await client.GetByteArrayAsync(url);
    }
}
