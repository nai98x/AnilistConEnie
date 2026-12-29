using AnilistConEnie.Application.Helpers;
using SkiaSharp;

namespace AnilistConEnie.Application.Aniversario;

/// <summary>
/// Avatar embebido en el aviso al sitio del aniversario, que solo acepta un PNG cuadrado de hasta 128 px y 16 KiB:
/// uno que no cumpla le hace rechazar el aviso entero.
/// </summary>
public static class AvatarAniversario
{
    public const int LadoMaximo = 128;
    public const int MaxBytes = 16 * 1024;

    private const string Prefijo = "data:image/png;base64,";
    private static readonly int[] Lados = [LadoMaximo, 112, 96, 80, 64, 48, 32];
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    /// <summary>
    /// Data URI de la imagen en el tamaño más grande que entra en el límite, o null si no es una imagen válida.
    /// </summary>
    public static string? DataUri(byte[] imagen)
    {
        if (ImageHelper.ObtenerFormato(imagen) is not { } formato) return null;

        using SKBitmap? original = SKBitmap.Decode(imagen);
        if (original is null) return null;

        if (formato.Extension == "png" && original.Width == original.Height && original.Width <= LadoMaximo && imagen.Length <= MaxBytes)
            return Codificar(imagen);

        int ladoOriginal = Math.Max(original.Width, original.Height);
        foreach (int lado in Lados.Select(x => Math.Min(x, ladoOriginal)).Distinct())
        {
            using SKBitmap? reducida = original.Resize(new SKSizeI(lado, lado), Sampling);
            using SKData? png = reducida?.Encode(SKEncodedImageFormat.Png, 100);
            if (png is not null && png.Size <= MaxBytes) return Codificar(png.ToArray());
        }

        return null;
    }

    private static string Codificar(byte[] png) => Prefijo + Convert.ToBase64String(png);
}
