namespace AnilistConEnie.Domain.Entities;

public class NicknamePermanente
{
    public long UserId { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public string? NicknameAnterior { get; set; }
}
