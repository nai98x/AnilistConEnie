using System.Security.Cryptography;
using System.Text.Json;

namespace AnilistConEnie.Application.Aniversario;

public static class HuellaAniversario
{
    public static string Calcular(string? apodo, string? nombreGlobal, string username, string avatarUrl, bool esAdmin) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes<string?[]>(
            [apodo, nombreGlobal, username, avatarUrl, esAdmin ? "1" : "0"])));
}
