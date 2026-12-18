namespace AnilistConEnie.Domain.Entities;

public class GrinchDiario
{
    public DateOnly Fecha { get; set; }

    public long EventoId { get; set; }

    public long UserId { get; set; }

    public string? NicknameAnterior { get; set; }

    public bool Finalizado { get; set; }

    public decimal Multiplicador { get; set; }
}
