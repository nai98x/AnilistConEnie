namespace AnilistConEnie.Domain.Interfaces;

public interface IAniversarioClient
{
    /// <summary>
    /// Pide al sitio del aniversario un enlace de acceso personal, de un solo uso, para el miembro.
    /// Quien tenga el enlace entra como ese miembro: no hay que loguearlo ni mostrarlo en público.
    /// </summary>
    Task<string> ObtenerEnlaceAsync(ulong guildId, ulong userId, string nombre, IReadOnlyCollection<ulong> roles, CancellationToken cancellationToken = default);
}
