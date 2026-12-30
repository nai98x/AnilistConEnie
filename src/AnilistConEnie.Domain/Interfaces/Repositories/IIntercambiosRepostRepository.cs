using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IIntercambiosRepostRepository
{
    Task<List<MensajeIntercambioRepost>> GetMensajes(ulong idMensajeHiloForo);
    Task SetMensaje(ulong idCanalHiloForo, ulong idMensajeHiloForo, ulong idCanalMensajeRepost, ulong idMensajeRepost);
    Task DeleteMensaje(ulong idMensajeHiloForo);
}
