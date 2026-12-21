namespace AnilistConEnie.Application.Moderation;

public static class RegistroModeracion
{
    /// <summary>
    /// Si una acción sobre un miembro va al log. Las sanciones (kick, ban, timeout) van siempre, también las
    /// que aplica un bot; el resto (roles, apodo, voz) solo si las hizo una persona sobre otra.
    /// </summary>
    public static bool Corresponde(bool esSancion, ulong responsableId, bool responsableEsBot, ulong objetivoId) =>
        responsableId != objetivoId && (esSancion || !responsableEsBot);
}
