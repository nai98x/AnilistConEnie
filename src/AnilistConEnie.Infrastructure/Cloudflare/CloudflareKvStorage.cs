using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Exceptions;
using Polly;
using Polly.Retry;

namespace AnilistConEnie.Infrastructure.Cloudflare;

/// <summary>
/// Imágenes en un namespace de Workers KV. Las sirve un Worker, que toma de la metadata de cada clave el
/// Content-Type y el hash (para el ETag); la fecha de subida la usa solo el bot.
/// </summary>
internal abstract class CloudflareKvStorage(HttpClient http, CloudflareKvCredenciales credenciales, string kvId)
{
    private const int LargoHash = 16;

    private static readonly ResiliencePipeline Pipeline = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = 2,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            Delay = TimeSpan.FromSeconds(1),
            ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>()
        })
        .Build();

    public async Task<List<string>> ListarClavesAsync(string prefijo, CancellationToken cancellationToken = default) =>
        [.. (await ListarAsync(prefijo, cancellationToken)).Select(x => x.Clave)];

    public async Task<List<ImagenGuardada>> ListarAsync(string prefijo, CancellationToken cancellationToken = default)
    {
        List<ImagenGuardada> imagenes = [];
        string? cursor = null;
        do
        {
            string ruta = $"keys?limit=1000&prefix={Uri.EscapeDataString(prefijo)}";
            if (!string.IsNullOrEmpty(cursor)) ruta += $"&cursor={Uri.EscapeDataString(cursor)}";

            Respuesta respuesta = await EnviarAsync(() => new HttpRequestMessage(HttpMethod.Get, Ruta(ruta)), cancellationToken);
            List<Clave> claves = respuesta.Result.Deserialize<List<Clave>>(JsonSerializerOptions.Web) ?? [];
            imagenes.AddRange(claves.Select(x => new ImagenGuardada(x.Name, x.Metadata?.Fecha)));
            cursor = respuesta.ResultInfo?.Cursor;
        } while (!string.IsNullOrEmpty(cursor));

        return imagenes;
    }

    public async Task SubirAsync(string clave, byte[] contenido, string contentType, CancellationToken cancellationToken = default)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(contenido))[..LargoHash];
        string metadata = JsonSerializer.Serialize(new { tipo = contentType, hash, fecha = DateTimeOffset.UtcNow });

        await EnviarAsync(() => new HttpRequestMessage(HttpMethod.Put, Ruta($"values/{Uri.EscapeDataString(clave)}"))
        {
            Content = new MultipartFormDataContent
            {
                { new ByteArrayContent(contenido), "\"value\"", clave },
                { new StringContent(metadata), "\"metadata\"" }
            }
        }, cancellationToken);
    }

    public Task EliminarAsync(string clave, CancellationToken cancellationToken = default) =>
        EnviarAsync(() => new HttpRequestMessage(HttpMethod.Delete, Ruta($"values/{Uri.EscapeDataString(clave)}")), cancellationToken);

    private Uri Ruta(string relativa) =>
        new($"{credenciales.ApiUrl.AbsoluteUri.TrimEnd('/')}/accounts/{credenciales.AccountId}/storage/kv/namespaces/{kvId}/{relativa}");

    private async Task<Respuesta> EnviarAsync(Func<HttpRequestMessage> crearPedido, CancellationToken cancellationToken)
    {
        try
        {
            return await Pipeline.ExecuteAsync(async token => await EnviarUnaVezAsync(crearPedido, token), cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new ImagenesStorageException("No se pudo conectar con Cloudflare.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ImagenesStorageException("Cloudflare no respondió a tiempo.", ex);
        }
        catch (JsonException ex)
        {
            throw new ImagenesStorageException("Cloudflare devolvió un JSON inválido.", ex);
        }
    }

    private async Task<Respuesta> EnviarUnaVezAsync(Func<HttpRequestMessage> crearPedido, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = crearPedido();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credenciales.Token);

        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        int status = (int)response.StatusCode;

        if (response.StatusCode == HttpStatusCode.TooManyRequests || status >= 500)
            throw new HttpRequestException($"Cloudflare respondió HTTP {status}.", null, response.StatusCode);

        if (!response.IsSuccessStatusCode)
            throw new ImagenesStorageException($"Cloudflare rechazó el pedido (HTTP {status}): {await response.Content.ReadAsStringAsync(cancellationToken)}");

        return await response.Content.ReadFromJsonAsync<Respuesta>(cancellationToken)
            ?? throw new ImagenesStorageException("Cloudflare devolvió una respuesta vacía.");
    }

    private sealed record Clave(string Name, Metadata? Metadata);

    private sealed record Metadata(DateTimeOffset? Fecha);

    private sealed record InfoResultado(string? Cursor);

    private sealed record Respuesta(
        JsonElement Result,
        [property: JsonPropertyName("result_info")] InfoResultado? ResultInfo);
}
