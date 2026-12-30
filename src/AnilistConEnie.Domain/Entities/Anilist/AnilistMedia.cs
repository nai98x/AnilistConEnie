namespace AnilistConEnie.Domain.Entities.Anilist;

/// <summary>
/// Media (anime/manga) de AniList con datos crudos y estructurados. El formateo para presentación
/// (unir géneros, marcar spoilers, armar fechas, etc.) es responsabilidad de la capa que lo consume.
/// </summary>
public record AnilistMedia
{
    public int Id { get; init; }
    public AnilistMediaTitle? Title { get; init; }
    public string? CoverImageUrl { get; init; }
    public string? BannerImageUrl { get; init; }
    public string SiteUrl { get; init; } = string.Empty;
    public string? Format { get; init; }
    public string? Status { get; init; }
    public int? Episodes { get; init; }
    public int? Chapters { get; init; }
    public int? SeasonYear { get; init; }
    public AnilistFuzzyDate? StartDate { get; init; }
    public AnilistFuzzyDate? EndDate { get; init; }
    public bool IsAdult { get; init; }
}

public record AnilistMediaTitle
{
    public string? Romaji { get; init; }
    public string? English { get; init; }
    public string? Native { get; init; }
}

/// <summary>Fecha "difusa" de AniList: cualquiera de sus componentes puede faltar.</summary>
public record AnilistFuzzyDate
{
    public int? Year { get; init; }
    public int? Month { get; init; }
    public int? Day { get; init; }
}
