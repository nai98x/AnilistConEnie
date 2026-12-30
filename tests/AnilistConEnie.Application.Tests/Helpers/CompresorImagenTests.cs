using AnilistConEnie.Application.Helpers;
using SkiaSharp;

namespace AnilistConEnie.Application.Tests.Helpers;

public class CompresorImagenTests
{
    private const int LadoMaximo = 256;
    private const int Calidad = 85;

    private static byte[] Imagen(int ancho, int alto, Func<int, int, SKColor> color, SKEncodedImageFormat formato = SKEncodedImageFormat.Png, int calidad = 100)
    {
        using SKBitmap bitmap = new(new SKImageInfo(ancho, alto, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (int x = 0; x < ancho; x++)
            for (int y = 0; y < alto; y++)
                bitmap.SetPixel(x, y, color(x, y));
        using SKData data = bitmap.Encode(formato, calidad);
        return data.ToArray();
    }

    private static Func<int, int, SKColor> Ruido()
    {
        Random random = new(1);
        return (_, _) => new SKColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
    }

    private static ImagenComprimida Comprimir(byte[] bytes) =>
        CompresorImagen.Comprimir(bytes, ImageHelper.ObtenerFormato(bytes)!, LadoMaximo, Calidad)!;

    private static byte[] ConOrientacion(byte[] jpeg, byte orientacion)
    {
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'M', (byte)'M', 0, 0x2A, 0, 0, 0, 8, 0, 1,
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientacion, 0, 0, 0, 0, 0, 0
        ];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    [Fact]
    public void Comprimir_NoisyPng_ReturnsLighterWebpWithSameSize()
    {
        byte[] bytes = Imagen(100, 60, Ruido());

        ImagenComprimida resultado = Comprimir(bytes);

        using SKBitmap bitmap = SKBitmap.Decode(resultado.Bytes);
        Assert.Equal(new FormatoImagen("webp", "image/webp"), resultado.Formato);
        Assert.Equal(resultado.Formato, ImageHelper.ObtenerFormato(resultado.Bytes));
        Assert.True(resultado.Bytes.Length < bytes.Length);
        Assert.Equal((100, 60), (bitmap.Width, bitmap.Height));
    }

    [Fact]
    public void Comprimir_LargerThanMaxSide_ScalesKeepingAspectRatio()
    {
        ImagenComprimida resultado = Comprimir(Imagen(512, 256, Ruido()));

        using SKBitmap bitmap = SKBitmap.Decode(resultado.Bytes);
        Assert.Equal((256, 128), (bitmap.Width, bitmap.Height));
    }

    [Fact]
    public void Comprimir_FlatColorsWithTransparency_KeepsExactPixels()
    {
        SKColor[] colores = [SKColors.Red, SKColors.Blue, SKColors.Transparent, SKColors.Lime];

        ImagenComprimida resultado = Comprimir(Imagen(200, 200, (x, y) => colores[(x / 10 + y / 10) % 4]));

        using SKBitmap bitmap = SKBitmap.Decode(resultado.Bytes);
        Assert.Equal("webp", resultado.Formato.Extension);
        Assert.Equal(SKColors.Red, bitmap.GetPixel(5, 5));
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(15, 5));
        Assert.Equal(0, bitmap.GetPixel(25, 5).Alpha);
        Assert.Equal(SKColors.Lime, bitmap.GetPixel(35, 5));
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 1, 1)]
    [InlineData(4, 0, 1)]
    [InlineData(5, 0, 0)]
    [InlineData(6, 1, 0)]
    [InlineData(7, 1, 1)]
    [InlineData(8, 0, 1)]
    public void Comprimir_JpegWithExifOrientation_AppliesItToPixels(byte orientacion, int esquinaX, int esquinaY)
    {
        Random random = new(1);
        byte[] jpeg = Imagen(120, 80, (x, y) => x < 40 && y < 40
            ? new SKColor((byte)random.Next(200, 256), 0, 0)
            : new SKColor(0, 0, (byte)random.Next(100, 256)), SKEncodedImageFormat.Jpeg);

        ImagenComprimida resultado = Comprimir(ConOrientacion(jpeg, orientacion));

        using SKBitmap bitmap = SKBitmap.Decode(resultado.Bytes);
        Assert.Equal("webp", resultado.Formato.Extension);
        Assert.Equal(orientacion >= 5 ? (80, 120) : (120, 80), (bitmap.Width, bitmap.Height));
        SKColor esquina = bitmap.GetPixel(esquinaX == 0 ? 15 : bitmap.Width - 15, esquinaY == 0 ? 15 : bitmap.Height - 15);
        Assert.True(esquina.Red > esquina.Blue);
    }

    [Fact]
    public void Comprimir_AlreadyLight_ReturnsOriginal()
    {
        byte[] bytes = Imagen(100, 100, Ruido(), SKEncodedImageFormat.Webp, calidad: 20);

        Assert.Same(bytes, Comprimir(bytes).Bytes);
    }

    [Fact]
    public void Comprimir_LightJpegWithoutMetadata_ReturnsOriginal()
    {
        byte[] bytes = Imagen(100, 100, Ruido(), SKEncodedImageFormat.Jpeg, calidad: 5);

        Assert.Same(bytes, Comprimir(bytes).Bytes);
    }

    [Fact]
    public void Comprimir_LightJpegWithExif_ReencodesWithoutMetadata()
    {
        byte[] bytes = ConOrientacion(Imagen(100, 100, Ruido(), SKEncodedImageFormat.Jpeg, calidad: 5), 1);

        ImagenComprimida resultado = Comprimir(bytes);

        Assert.Equal("webp", resultado.Formato.Extension);
        Assert.Equal(-1, resultado.Bytes.AsSpan().IndexOf("Exif"u8));
        Assert.Equal(-1, resultado.Bytes.AsSpan().IndexOf("EXIF"u8));
    }

    [Fact]
    public void Comprimir_UndecodableJpegWithExif_ReturnsNull()
    {
        byte[] jpeg = ConOrientacion(Imagen(100, 100, Ruido(), SKEncodedImageFormat.Jpeg), 1);
        byte[] truncada = jpeg[..(jpeg.Length / 2)];

        Assert.Null(CompresorImagen.Comprimir(truncada, new FormatoImagen("jpg", "image/jpeg"), LadoMaximo, Calidad));
    }

    [Fact]
    public void Comprimir_AnimatedGif_ReturnsOriginal()
    {
        const string cuadro = "21F90401000000002C00000000010001000002024401003B";
        byte[] bytes = Convert.FromHexString("47494638396101000100800000000000FFFFFF" + cuadro[..^2] + cuadro);

        ImagenComprimida resultado = Comprimir(bytes);

        Assert.Same(bytes, resultado.Bytes);
        Assert.Equal("gif", resultado.Formato.Extension);
    }

    [Fact]
    public void Comprimir_AnimatedPng_ReturnsOriginal()
    {
        byte[] png = Imagen(100, 100, Ruido());
        byte[] acTL = [0, 0, 0, 8, .. "acTL"u8, 0, 0, 0, 2, 0, 0, 0, 0, 0xF3, 0x8D, 0x93, 0x70];
        byte[] bytes = [.. png[..33], .. acTL, .. png[33..]];

        Assert.Same(bytes, Comprimir(bytes).Bytes);
    }

    [Fact]
    public void Comprimir_ArbitraryBytes_ReturnsOriginal()
    {
        byte[] bytes = "esto no es una imagen"u8.ToArray();

        Assert.Same(bytes, CompresorImagen.Comprimir(bytes, new FormatoImagen("png", "image/png"), LadoMaximo, Calidad)!.Bytes);
    }
}
