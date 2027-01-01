namespace AnilistConEnie.Domain.Entities;

public class MensajeDestacado
{
    public ulong MensajeId { get; set; }

    public ulong CanalId { get; set; }

    public ulong AutorId { get; set; }

    public string Contenido { get; set; } = string.Empty;

    public int Estrellas { get; set; }

    public DateTime Fecha { get; set; }

    public ulong StarboardCanalId { get; set; }

    public ulong StarboardMensajeId { get; set; }
}
