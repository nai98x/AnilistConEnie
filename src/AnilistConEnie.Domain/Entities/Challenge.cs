namespace AnilistConEnie.Domain.Entities;

public class Challenge
{
    public long Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string Link { get; set; } = string.Empty;

    public bool Disponible { get; set; }

    public DateTime? Vencimiento { get; set; }

    public int MaxCompletados { get; set; } = 1;

    public long CategoriaId { get; set; }
}
