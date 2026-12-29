using AnilistConEnie.Application.Aniversario;
using SkiaSharp;

namespace AnilistConEnie.Application.Tests.Aniversario;

public class AvatarAniversarioTests
{
    private const string Prefijo = "data:image/png;base64,";

    private static byte[] Imagen(int ancho, int alto, bool ruido, SKEncodedImageFormat formato = SKEncodedImageFormat.Png)
    {
        Random random = new(1);
        using SKBitmap bitmap = new(new SKImageInfo(ancho, alto, SKColorType.Rgba8888, SKAlphaType.Opaque));
        for (int x = 0; x < ancho; x++)
            for (int y = 0; y < alto; y++)
                bitmap.SetPixel(x, y, ruido ? new SKColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)) : SKColors.Red);
        using SKData data = bitmap.Encode(formato, 100);
        return data.ToArray();
    }

    private static byte[] Bytes(string? dataUri)
    {
        Assert.NotNull(dataUri);
        Assert.StartsWith(Prefijo, dataUri);
        return Convert.FromBase64String(dataUri[Prefijo.Length..]);
    }

    private static void AssertAceptado(byte[] png)
    {
        using SKBitmap bitmap = SKBitmap.Decode(png);
        Assert.True(png.Length <= AvatarAniversario.MaxBytes);
        Assert.Equal(bitmap.Width, bitmap.Height);
        Assert.InRange(bitmap.Width, 1, AvatarAniversario.LadoMaximo);
    }

    [Fact]
    public void DataUri_PngWithinLimits_KeepsOriginalBytes()
    {
        byte[] imagen = Imagen(128, 128, ruido: false);

        Assert.Equal(imagen, Bytes(AvatarAniversario.DataUri(imagen)));
    }

    [Theory]
    [InlineData(128, 128, true, SKEncodedImageFormat.Png)]
    [InlineData(512, 512, true, SKEncodedImageFormat.Png)]
    [InlineData(256, 256, false, SKEncodedImageFormat.Png)]
    [InlineData(128, 64, false, SKEncodedImageFormat.Png)]
    [InlineData(20, 20, false, SKEncodedImageFormat.Webp)]
    public void DataUri_ImageOutsideLimits_ReturnsAcceptedPng(int ancho, int alto, bool ruido, SKEncodedImageFormat formato)
    {
        AssertAceptado(Bytes(AvatarAniversario.DataUri(Imagen(ancho, alto, ruido, formato))));
    }

    [Fact]
    public void DataUri_ArbitraryBytes_ReturnsNull()
    {
        Assert.Null(AvatarAniversario.DataUri("esto no es una imagen"u8.ToArray()));
    }

    [Fact]
    public void DataUri_Empty_ReturnsNull()
    {
        Assert.Null(AvatarAniversario.DataUri([]));
    }
}
