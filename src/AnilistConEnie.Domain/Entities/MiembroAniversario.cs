namespace AnilistConEnie.Domain.Entities;

/// <summary>Datos de un miembro que se le informan al sitio del aniversario.</summary>
/// <param name="Avatar">PNG como data URI; si es <c>null</c>, el sitio conserva la última foto que tenga.</param>
public sealed record MiembroAniversario(
    ulong GuildId,
    ulong UserId,
    string Nombre,
    string? Apodo,
    string? NombreGlobal,
    string Username,
    IReadOnlyCollection<ulong> Roles,
    string? Avatar);
