namespace AnilistConEnie.Domain.Entities;

public sealed record SubidasImagen
{
    public long UserId { get; init; }

    public DateOnly Dia { get; init; }

    public int Cantidad { get; init; }

    public DateTime ProximaPermitida { get; init; }
}
