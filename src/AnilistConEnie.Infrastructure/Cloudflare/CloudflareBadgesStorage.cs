using AnilistConEnie.Domain.Interfaces;

namespace AnilistConEnie.Infrastructure.Cloudflare;

internal sealed class CloudflareBadgesStorage(HttpClient http, CloudflareKvCredenciales credenciales)
    : CloudflareKvStorage(http, credenciales, credenciales.KvBadges), IBadgesStorage;
