namespace AnilistConEnie.Domain.Entities;

public class MultiplicadorXp
{
    public long Id { get; set; }

    public decimal Multiplicador { get; set; }

    public DateTime Desde { get; set; }

    public DateTime Hasta { get; set; }
}
