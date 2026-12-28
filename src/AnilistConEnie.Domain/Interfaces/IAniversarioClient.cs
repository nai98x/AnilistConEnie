using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces;

public interface IAniversarioClient
{
    /// <summary>
    /// Pide al sitio del aniversario un enlace de acceso personal, de un solo uso, para el miembro.
    /// Quien tenga el enlace entra como ese miembro: no hay que loguearlo ni mostrarlo en público.
    /// </summary>
    Task<AccesoAniversario> ObtenerEnlaceAsync(MiembroAniversario miembro, CancellationToken cancellationToken = default);

    /// <summary>Actualiza nombre, avatar y permisos del miembro. Devuelve si el sitio pudo copiar el avatar.</summary>
    Task<bool> ActualizarMiembroAsync(MiembroAniversario miembro, EventoAniversario evento, CancellationToken cancellationToken = default);

    /// <summary>Avisa que el miembro dejó el servidor: el sitio le cierra las sesiones y suspende su participación.</summary>
    Task InformarSalidaAsync(ulong guildId, ulong userId, EventoAniversario evento, CancellationToken cancellationToken = default);
}
