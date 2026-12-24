using AnilistConEnie.Domain.Enum;

namespace AnilistConEnie.Application.Triggers;

/// <summary>
/// Estado de un trigger mientras se crea o edita, antes de guardarlo.
/// </summary>
public sealed record TriggerBorrador
{
    public string Nombre { get; init; } = string.Empty;

    public TipoTrigger? Tipo { get; init; }

    public string Texto { get; init; } = string.Empty;

    public string ImageUrl { get; init; } = string.Empty;
}
