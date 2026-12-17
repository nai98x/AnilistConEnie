namespace AnilistConEnie.Domain.Entities;

public class UsuarioBadge
{
    public string Challenge { get; set; } = string.Empty;

    public string Link { get; set; } = string.Empty;

    public long CategoriaId { get; set; }

    public long BadgeId { get; set; }

    public string Url { get; set; } = string.Empty;

    /// <summary>Posición del badge dentro de su challenge, desde 1.</summary>
    public int Numero { get; set; }

    /// <summary>Cantidad de badges del challenge.</summary>
    public int Total { get; set; }
}
