namespace AnilistConEnie.Infrastructure.Cloudflare;

public sealed record CloudflareKvCredenciales(Uri ApiUrl, string AccountId, string Token, string KvBadges, string KvUsuarios);
