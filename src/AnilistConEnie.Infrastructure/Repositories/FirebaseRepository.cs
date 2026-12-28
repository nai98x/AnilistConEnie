using AnilistConEnie.Infrastructure.Firebase;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Google.Cloud.Storage.V1;

namespace AnilistConEnie.Infrastructure.Repositories;

// Única superficie Firebase del bot: la subida de imágenes a Storage (/subirimagen y el avatar de /aniversario).
public class FirebaseRepository(FirebaseService firebase) : IFirebaseRepository
{
    public async Task<string> UploadImageAsync(Stream stream, string fileName, string contentType, ulong userId)
    {
        (StorageClient client, string bucket) = await firebase.GetAnilistConEnieStorageAsync();

        string objectName = $"ImagenesUsuarios/{userId}/{fileName}";
        string token = Guid.NewGuid().ToString();

        Google.Apis.Storage.v1.Data.Object metadata = new()
        {
            Bucket = bucket,
            Name = objectName,
            ContentType = contentType,
            Metadata = new Dictionary<string, string> { ["firebaseStorageDownloadTokens"] = token }
        };

        await client.UploadObjectAsync(metadata, stream);

        string encodedPath = Uri.EscapeDataString(objectName);
        return $"https://firebasestorage.googleapis.com/v0/b/{bucket}/o/{encodedPath}?alt=media&token={token}";
    }
}
