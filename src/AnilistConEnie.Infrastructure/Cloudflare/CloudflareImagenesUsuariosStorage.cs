using AnilistConEnie.Domain.Interfaces;

namespace AnilistConEnie.Infrastructure.Cloudflare;

internal sealed class CloudflareImagenesUsuariosStorage(HttpClient http, CloudflareKvCredenciales credenciales)
    : CloudflareKvStorage(http, credenciales, credenciales.KvUsuarios), IImagenesUsuariosStorage;
