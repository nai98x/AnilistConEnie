namespace AnilistConEnie.Application.Challenges;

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

    public IReadOnlyList<string> Badges { get; init; } = [];
}
