namespace AnilistConEnie.Infrastructure.Cloudflare;

public sealed record CloudflareKvCredenciales(Uri ApiUrl, string AccountId, string KvId, string Token);
