using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnilistConEnie.Application.Aniversario;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Exceptions;
using AnilistConEnie.Domain.Interfaces;
using Polly;
using Polly.Retry;

namespace AnilistConEnie.Infrastructure.Aniversario;

internal sealed class AniversarioClient(HttpClient http, AniversarioCredenciales credenciales) : IAniversarioClient
{
    // Para el sitio, un avatarUrl en null borra la foto guardada: los campos sin valor se omiten.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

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

    public async Task<AccesoAniversario> ObtenerEnlaceAsync(MiembroAniversario miembro, CancellationToken cancellationToken = default)
    {
        Respuesta respuesta = await EnviarAsync(CuerpoMiembro("link", miembro), cancellationToken);

        return EnlaceAniversario.EsValido(credenciales.Url, respuesta.Link)
            ? new AccesoAniversario(respuesta.Link!, respuesta.AvatarWarning is null)
            : throw new AniversarioApiException("El sitio del aniversario devolvió un enlace con un formato u origen inesperado.");
    }

    public async Task<bool> ActualizarMiembroAsync(MiembroAniversario miembro, EventoAniversario evento, CancellationToken cancellationToken = default)
    {
        Respuesta respuesta = await EnviarAsync(CuerpoMiembro("member_update", miembro, evento), cancellationToken);
        return respuesta.AvatarWarning is null;
    }

    public async Task InformarSalidaAsync(ulong guildId, ulong userId, EventoAniversario evento, CancellationToken cancellationToken = default) =>
        await EnviarAsync(new Pedido("member_leave", Id(guildId), Id(userId), EventId: evento.Id, OccurredAt: Fecha(evento)), cancellationToken);

    private static Pedido CuerpoMiembro(string op, MiembroAniversario miembro, EventoAniversario? evento = null) =>
        new(op, Id(miembro.GuildId), Id(miembro.UserId),
            evento?.Id,
            evento is null ? null : Fecha(evento),
            miembro.Nombre,
            miembro.Apodo,
            miembro.NombreGlobal,
            miembro.Username,
            miembro.Roles.Select(Id).ToArray(),
            miembro.AvatarUrl);

    private static string Id(ulong id) => id.ToString(CultureInfo.InvariantCulture);

    private static string Fecha(EventoAniversario evento) =>
        evento.Fecha.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private async Task<Respuesta> EnviarAsync(Pedido pedido, CancellationToken cancellationToken)
    {
        try
        {
            return await Pipeline.ExecuteAsync(async token => await EnviarUnaVezAsync(pedido, token), cancellationToken);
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
    }

    private async Task<Respuesta> EnviarUnaVezAsync(Pedido pedido, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(credenciales.Url, "/api/event"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credenciales.BotSecret);
        // El sitio exige el Content-Type exacto: con el charset que agrega JsonContent por defecto responde 400.
        request.Content = JsonContent.Create(pedido, new MediaTypeHeaderValue("application/json"), Json);

        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        int status = (int)response.StatusCode;

        if (response.StatusCode == HttpStatusCode.Conflict || status >= 500)
            throw new HttpRequestException($"El sitio del aniversario respondió HTTP {status}.", null, response.StatusCode);

        string? tipo = response.Content.Headers.ContentType?.MediaType;
        if (!response.IsSuccessStatusCode || tipo != "application/json")
            throw new AniversarioApiException($"El sitio del aniversario rechazó el pedido (HTTP {status}, {tipo ?? "sin Content-Type"}).");

        return await response.Content.ReadFromJsonAsync<Respuesta>(Json, cancellationToken)
            ?? throw new AniversarioApiException("El sitio del aniversario devolvió una respuesta vacía.");
    }

    private sealed record Pedido(
        string Op,
        string Guild,
        string Uid,
        string? EventId = null,
        string? OccurredAt = null,
        string? Name = null,
        string? Nick = null,
        string? GlobalName = null,
        string? Username = null,
        string[]? Roles = null,
        string? AvatarUrl = null);

    private sealed record Respuesta(string? Link, string? AvatarWarning);
}
