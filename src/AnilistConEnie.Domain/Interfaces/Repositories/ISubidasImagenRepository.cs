using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface ISubidasImagenRepository
{
    Task<SubidasImagen?> Obtener(ulong userId);
    Task Upsert(SubidasImagen subidas);
}
