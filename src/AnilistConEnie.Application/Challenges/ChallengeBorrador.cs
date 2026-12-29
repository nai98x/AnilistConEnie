namespace AnilistConEnie.Application.Challenges;

/// <summary>
/// Badge dentro del borrador. <see cref="Id"/> es null para uno agregado que todavía no se guardó; mientras
/// conserve su id, los usuarios que ya lo obtuvieron lo mantienen aunque cambie la imagen.
/// <see cref="Url"/> es su link fijo (null hasta que se publica por primera vez) e <see cref="ImagenNueva"/>
/// el adjunto de Discord que falta publicar.
/// </summary>
public sealed record BadgeBorrador(long? Id, string? Url, string? ImagenNueva = null)
{
    public string Vista => ImagenNueva ?? Url ?? string.Empty;
}

/// <summary>
/// Archivo adjuntado en el editor, tal como lo declara Discord.
/// </summary>
public sealed record ImagenAdjunta(string Url, string? ContentType, long Tamano);

/// <summary>
/// Estado de un challenge mientras se crea o edita, antes de guardarlo. <see cref="Id"/> es null para uno nuevo.
/// </summary>
public sealed record ChallengeBorrador
{
    public long? Id { get; init; }

    public string Nombre { get; init; } = string.Empty;

    public string Link { get; init; } = string.Empty;

    public bool Disponible { get; init; } = true;

    public DateTime? Vencimiento { get; init; }

    public int MaxCompletados { get; init; } = 1;

    public long? CategoriaId { get; init; }

    public IReadOnlyList<BadgeBorrador> Badges { get; init; } = [];
}
