namespace AnilistConEnie.Domain.Entities;

public class MultiplicadorXp
{
    public long Id { get; set; }

    public decimal Multiplicador { get; set; }

    public DateTime Desde { get; set; }

    public DateTime Hasta { get; set; }

    /// <summary>Usuario al que se le dio la promoción; null si es general.</summary>
    public long? UserId { get; set; }
}
