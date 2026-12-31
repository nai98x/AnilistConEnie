namespace AnilistConEnie.Domain.Entities;

/// <summary>Registros de XP de un usuario más cercanos a una fecha: el último hasta ella y el primero posterior.</summary>
public class XpDiarioVecinos
{
    public long UserId { get; set; }

    public DateTime? FechaPrevia { get; set; }

    public long? XpPrevia { get; set; }

    public DateTime? FechaSiguiente { get; set; }

    public long? XpSiguiente { get; set; }
}
