namespace AnilistConEnie.Domain.Interfaces.Repositories;

public interface IFirebaseRepository
{
    Task<string> UploadImageAsync(Stream stream, string fileName, string contentType, ulong userId);
}
