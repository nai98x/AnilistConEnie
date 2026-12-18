namespace AnilistConEnie.Domain.Entities;

public class GrinchEvento
{
    public long Id { get; set; }

    public decimal Multiplicador { get; set; }

    public DateOnly Desde { get; set; }

    public DateOnly Hasta { get; set; }
}
