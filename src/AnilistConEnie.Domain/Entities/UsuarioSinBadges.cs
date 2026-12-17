namespace AnilistConEnie.Domain.Entities;

public class UsuarioSinBadges
{
    public long UserId { get; set; }

    public string? AnilistUrl { get; set; }

    public int Completados { get; set; }
}
