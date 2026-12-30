using SkiaSharp;

namespace AnilistConEnie.Application.Helpers;

public sealed record ImagenComprimida(byte[] Bytes, FormatoImagen Formato);

/// <summary>Reduce el peso de una imagen estática pasándola a WebP y achicándola si supera un lado máximo.</summary>
public static class CompresorImagen
{
    // Una imagen de pocos bytes puede ocupar gigas ya descomprimida.
    private const long MaxPixeles = 50_000_000;
    private const double AhorroMinimo = 0.1;
    private const float EsfuerzoSinPerdida = 50;

    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    /// <summary>
    /// Imagen comprimida, o la original si es animada, demasiado grande para procesarla o si comprimirla no ahorra
    /// lo suficiente. Usa WebP sin pérdida cuando no pesa más que con pérdida (capturas, dibujos de colores planos).
    /// Una imagen estática con metadatos (EXIF, ubicación) nunca se devuelve original: si no se pudo recodificar, da null.
    /// </summary>
    public static ImagenComprimida? Comprimir(byte[] bytes, FormatoImagen formato, int ladoMaximo, int calidad)
    {

        using SKData datos = SKData.CreateCopy(bytes);
        using SKCodec? codec = SKCodec.Create(datos);
        if (codec is null || codec.FrameCount > 1 || EsPngAnimado(bytes))
            return new ImagenComprimida(bytes, formato);

        bool conMetadatos = TieneMetadatos(bytes, formato);
        ImagenComprimida? original = conMetadatos ? null : new ImagenComprimida(bytes, formato);
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixeles) return original;

        SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888,
            codec.Info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        using SKBitmap decodificada = new(info);
        if (codec.GetPixels(info, decodificada.GetPixels()) != SKCodecResult.Success) return original;

        using SKBitmap final = Preparar(decodificada, codec.EncodedOrigin, ladoMaximo);
        using SKPixmap pixeles = final.PeekPixels();

        using SKData? conPerdida = pixeles.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, calidad));
        using SKData? sinPerdida = formato.Extension == "jpg"
            ? null
            : pixeles.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, EsfuerzoSinPerdida));

        SKData? mejor = sinPerdida is not null && (conPerdida is null || sinPerdida.Size <= conPerdida.Size) ? sinPerdida : conPerdida;
        return mejor is not null && (conMetadatos || mejor.Size <= bytes.Length * (1 - AhorroMinimo))
            ? new ImagenComprimida(mejor.ToArray(), new FormatoImagen("webp", "image/webp"))
            : original;
    }

    // Busca las marcas sin recorrer la estructura del archivo: una coincidencia casual solo hace que se recodifique.
    private static bool TieneMetadatos(ReadOnlySpan<byte> bytes, FormatoImagen formato) => formato.Extension switch
    {
        "jpg" => bytes.IndexOf("Exif\0"u8) >= 0 || bytes.IndexOf("http://ns.adobe.com/"u8) >= 0 || bytes.IndexOf("Photoshop 3.0"u8) >= 0,
        "png" => bytes.IndexOf("eXIf"u8) >= 0 || bytes.IndexOf("tEXt"u8) >= 0 || bytes.IndexOf("zTXt"u8) >= 0 || bytes.IndexOf("iTXt"u8) >= 0,
        "webp" => bytes.IndexOf("EXIF"u8) >= 0 || bytes.IndexOf("XMP "u8) >= 0,
        _ => false
    };

    // Skia decodifica solo el primer cuadro de un APNG y no avisa que hay más: lo delata el bloque acTL, previo a los píxeles.
    private static bool EsPngAnimado(ReadOnlySpan<byte> bytes)
    {
        int pixeles = bytes.IndexOf("IDAT"u8);
        return bytes.Length > 4 && bytes[1..4].SequenceEqual("PNG"u8) && pixeles > 0 && bytes[..pixeles].IndexOf("acTL"u8) > 0;
    }

    // La orientación de las fotos de celular va en el EXIF, que WebP no conserva: hay que aplicarla a los píxeles.
    private static SKBitmap Preparar(SKBitmap bitmap, SKEncodedOrigin orientacion, int ladoMaximo)
    {
        int ancho = bitmap.Width, alto = bitmap.Height;
        float escala = Math.Min(1f, (float)ladoMaximo / Math.Max(ancho, alto));
        bool girada = orientacion >= SKEncodedOrigin.LeftTop;

        int anchoFinal = Math.Max(1, (int)Math.Round((girada ? alto : ancho) * escala));
        int altoFinal = Math.Max(1, (int)Math.Round((girada ? ancho : alto) * escala));

        SKBitmap final = new(bitmap.Info.WithSize(anchoFinal, altoFinal));
        using SKCanvas canvas = new(final);
        using SKImage imagen = SKImage.FromBitmap(bitmap);
        using SKPaint paint = new() { BlendMode = SKBlendMode.Src };
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(anchoFinal / (float)(girada ? alto : ancho), altoFinal / (float)(girada ? ancho : alto));
        canvas.Concat(Matriz(orientacion, ancho, alto));
        canvas.DrawImage(imagen, 0, 0, escala < 1f ? Sampling : SKSamplingOptions.Default, paint);
        return final;
    }

    private static SKMatrix Matriz(SKEncodedOrigin orientacion, int ancho, int alto) => orientacion switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, ancho, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, ancho, 0, -1, alto, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, alto, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, alto, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, alto, -1, 0, ancho, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, ancho, 0, 0, 1),
        _ => SKMatrix.Identity
    };
}
