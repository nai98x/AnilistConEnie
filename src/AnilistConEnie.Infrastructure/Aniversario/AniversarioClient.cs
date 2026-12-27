using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AnilistConEnie.Application.Aniversario;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces;
using Polly;
using Polly.Retry;

namespace AnilistConEnie.Infrastructure.Aniversario;

internal sealed class AniversarioClient(HttpClient http, AniversarioCredenciales credenciales) : IAniversarioClient
{
    private static readonly ResiliencePipeline Pipeline = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = 2,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            Delay = TimeSpan.FromMilliseconds(500),
            ShouldHandle = new PredicateBuilder()
                .Handle<HttpRequestException>()
                .Handle<TaskCanceledException>()
        })
        .Build();

    public async Task<string> ObtenerEnlaceAsync(ulong guildId, ulong userId, string nombre, IReadOnlyCollection<ulong> roles, CancellationToken cancellationToken = default)
    {
        var cuerpo = new
        {
            op = "link",
            guild = guildId.ToString(CultureInfo.InvariantCulture),
            uid = userId.ToString(CultureInfo.InvariantCulture),
            name = nombre,
            roles = roles.Select(rol => rol.ToString(CultureInfo.InvariantCulture)).ToArray()
        };

        string? enlace;
        try
        {
            enlace = await Pipeline.ExecuteAsync(async token => await PedirEnlaceAsync(cuerpo, token), cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new AniversarioApiException("No se pudo conectar con el sitio del aniversario.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AniversarioApiException("El sitio del aniversario no respondió a tiempo.", ex);
        }
        catch (JsonException ex)
        {
            throw new AniversarioApiException("El sitio del aniversario devolvió un JSON inválido.", ex);
        }

        return EnlaceAniversario.EsValido(credenciales.Url, enlace)
            ? enlace!
            : throw new AniversarioApiException("El sitio del aniversario devolvió un enlace con un formato u origen inesperado.");
    }

    private async Task<string?> PedirEnlaceAsync(object cuerpo, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(credenciales.Url, "/api/event"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credenciales.BotSecret);
        // El sitio exige el Content-Type exacto: con el charset que agrega JsonContent por defecto responde 400.
        request.Content = JsonContent.Create(cuerpo, new MediaTypeHeaderValue("application/json"));

        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        int status = (int)response.StatusCode;

        if (response.StatusCode == HttpStatusCode.Conflict || status >= 500)
            throw new HttpRequestException($"El sitio del aniversario respondió HTTP {status}.", null, response.StatusCode);

        string? tipo = response.Content.Headers.ContentType?.MediaType;
        if (!response.IsSuccessStatusCode || tipo != "application/json")
            throw new AniversarioApiException($"El sitio del aniversario rechazó el pedido (HTTP {status}, {tipo ?? "sin Content-Type"}).");

        return (await response.Content.ReadFromJsonAsync<EnlaceResponse>(cancellationToken))?.Link;
    }

    private sealed record EnlaceResponse(string? Link);
}
