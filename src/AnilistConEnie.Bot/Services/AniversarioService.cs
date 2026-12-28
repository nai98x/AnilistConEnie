using System.Collections.Concurrent;
using System.Threading.Channels;
using AnilistConEnie.Application.Aniversario;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Entities;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnilistConEnie.Bot.Services;

/// <summary>
/// Integración con el sitio del aniversario. Es accesoria: ningún fallo sale de acá, solo queda como
/// warning, y los avisos de cambios y salidas se procesan en una cola propia, en orden.
/// </summary>
public class AniversarioService(
    IAniversarioClient client,
    IAniversarioParticipantesRepository participantesRepository,
    IFirebaseRepository firebaseRepository,
    IHttpClientFactory httpClientFactory,
    BotConfiguration config,
    ILogger<AniversarioService> logger) : BackgroundService
{
    // Nombre fijo: cada subida pisa la anterior, así Storage guarda un solo avatar por miembro.
    private const string ArchivoAvatar = "aniversario-avatar";
    private const ushort TamanioAvatar = 128;
    private const int CapacidadCola = 1000;
    private static readonly TimeSpan TimeoutAvatar = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan EsperaReintentoCarga = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<ulong, string?> _huellas = new();
    private readonly Channel<Aviso> _cola = Channel.CreateBounded<Aviso>(
        new BoundedChannelOptions(CapacidadCola) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    private sealed record Aviso(string Contexto, Func<CancellationToken, Task> Procesar);

    /// <summary>Enlace de acceso personal del miembro, o <c>null</c> si no se pudo obtener.</summary>
    public async Task<string?> ObtenerEnlaceAsync(DiscordMember miembro)
    {
        try
        {
            string huella = Huella(miembro);
            MiembroAniversario datos = await DatosAsync(miembro);
            AccesoAniversario acceso = await client.ObtenerEnlaceAsync(datos);

            string? sincronizada = HuellaSincronizada(huella, datos, acceso.AvatarCopiado);
            Encolar($"registrar al participante {miembro.Id}", _ => GuardarAsync(miembro.Id, sincronizada));
            return acceso.Enlace;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Aniversario: no se pudo obtener el enlace de {UserId}", miembro.Id);
            return null;
        }
    }

    public void MiembroActualizado(DiscordMember miembro)
    {
        EventoAniversario evento = NuevoEvento();
        Encolar($"actualizar a {miembro.Id}", token => ActualizarAsync(miembro, evento, token));
    }

    public void MiembroSalio(ulong guildId, ulong userId)
    {
        EventoAniversario evento = NuevoEvento();
        Encolar($"informar la salida de {userId}", token => InformarSalidaAsync(guildId, userId, evento, token));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!await CargarParticipantesAsync())
                await Task.Delay(EsperaReintentoCarga, stoppingToken);

            await foreach (Aviso aviso in _cola.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await aviso.Procesar(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Aniversario: no se pudo {Contexto}", aviso.Contexto);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task<bool> CargarParticipantesAsync()
    {
        try
        {
            foreach (ParticipanteAniversario participante in await participantesRepository.Lista())
                _huellas[(ulong)participante.UserId] = participante.Huella;
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Aniversario: no se pudieron cargar los participantes, se reintenta en {Minutos} minutos", EsperaReintentoCarga.TotalMinutes);
            return false;
        }
    }

    private async Task ActualizarAsync(DiscordMember miembro, EventoAniversario evento, CancellationToken token)
    {
        if (!_huellas.TryGetValue(miembro.Id, out string? anterior)) return;

        string huella = Huella(miembro);
        if (huella == anterior) return;

        MiembroAniversario datos = await DatosAsync(miembro);
        bool avatarCopiado = await client.ActualizarMiembroAsync(datos, evento, token);
        await GuardarAsync(miembro.Id, HuellaSincronizada(huella, datos, avatarCopiado));
    }

    private async Task InformarSalidaAsync(ulong guildId, ulong userId, EventoAniversario evento, CancellationToken token)
    {
        if (!_huellas.ContainsKey(userId)) return;

        await client.InformarSalidaAsync(guildId, userId, evento, token);
        _huellas.TryRemove(userId, out _);
        await participantesRepository.Borrar(userId);
    }

    private async Task GuardarAsync(ulong userId, string? huella)
    {
        _huellas[userId] = huella;
        await participantesRepository.Upsert(userId, huella);
    }

    private void Encolar(string contexto, Func<CancellationToken, Task> procesar) => _cola.Writer.TryWrite(new Aviso(contexto, procesar));

    private static EventoAniversario NuevoEvento() => new(Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow);

    private bool EsAdmin(DiscordMember miembro) => miembro.Roles.Any(x => x.Id == config.Roles.KamiSama);

    private static string UrlAvatar(DiscordMember miembro) => miembro.AvatarUrlPreferido(MediaFormat.Png, TamanioAvatar);

    private string Huella(DiscordMember miembro) =>
        HuellaAniversario.Calcular(miembro.Nickname, miembro.GlobalName, miembro.Username, UrlAvatar(miembro), EsAdmin(miembro));

    // Sin huella, el próximo cambio del miembro vuelve a enviar todo, incluido el avatar que faltó.
    private string? HuellaSincronizada(string huella, MiembroAniversario datos, bool avatarCopiado)
    {
        if (!avatarCopiado)
            logger.LogWarning("Aniversario: el sitio no pudo copiar el avatar de {UserId}", datos.UserId);

        return avatarCopiado && datos.AvatarUrl is not null ? huella : null;
    }

    private async Task<MiembroAniversario> DatosAsync(DiscordMember miembro) => new(
        config.GuildId,
        miembro.Id,
        miembro.DisplayName,
        miembro.Nickname,
        miembro.GlobalName,
        miembro.Username,
        EsAdmin(miembro) ? [config.Roles.KamiSama] : [],
        await SubirAvatarAsync(miembro));

    private async Task<string?> SubirAvatarAsync(DiscordMember miembro)
    {
        try
        {
            return await DescargarYSubirAsync(miembro).WaitAsync(TimeoutAvatar);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Aniversario: no se pudo subir el avatar de {UserId}", miembro.Id);
            return null;
        }
    }

    private async Task<string> DescargarYSubirAsync(DiscordMember miembro)
    {
        byte[] bytes = await httpClientFactory.CreateClient().GetByteArrayAsync(UrlAvatar(miembro));
        using MemoryStream stream = new(bytes);
        return await firebaseRepository.UploadImageAsync(stream, $"{ArchivoAvatar}.png", "image/png", miembro.Id);
    }
}
