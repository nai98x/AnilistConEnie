using AnilistConEnie.Application.Helpers;
using SkiaSharp;

namespace AnilistConEnie.Application.Tests.Helpers;

public class ImageHelperTests
{
    private const string Gif1x1 = "47494638396101000100800000000000FFFFFF21F90401000000002C00000000010001000002024401003B";
    private const string Bmp1x1 = "424D3A0000000000000036000000280000000100000001000000010018000000000004000000000000000000000000000000000000000000FF00";

    private static byte[] Imagen(SKEncodedImageFormat formato)
    {
        using SKSurface surface = SKSurface.Create(new SKImageInfo(2, 2));
        surface.Canvas.Clear(SKColors.Red);
        using SKImage snapshot = surface.Snapshot();
        using SKData data = snapshot.Encode(formato, 100);
        return data.ToArray();
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png, "png", "image/png")]
    [InlineData(SKEncodedImageFormat.Jpeg, "jpg", "image/jpeg")]
    [InlineData(SKEncodedImageFormat.Webp, "webp", "image/webp")]
    public void ObtenerFormato_EncodedImage_ReturnsRealFormat(SKEncodedImageFormat formato, string extension, string contentType)
    {
        Assert.Equal(new FormatoImagen(extension, contentType), ImageHelper.ObtenerFormato(Imagen(formato)));
    }

    [Theory]
    [InlineData(Gif1x1, "gif", "image/gif")]
    [InlineData(Bmp1x1, "bmp", "image/bmp")]
    public void ObtenerFormato_RawImage_ReturnsRealFormat(string hex, string extension, string contentType)
    {
        Assert.Equal(new FormatoImagen(extension, contentType), ImageHelper.ObtenerFormato(Convert.FromHexString(hex)));
    }

    [Fact]
    public void ObtenerFormato_ArbitraryBytes_ReturnsNull()
    {
        Assert.Null(ImageHelper.ObtenerFormato("esto no es una imagen"u8.ToArray()));
    }

    [Fact]
    public void ObtenerFormato_Empty_ReturnsNull()
    {
        Assert.Null(ImageHelper.ObtenerFormato([]));
    }
}
