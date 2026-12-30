namespace AnilistConEnie.Domain.Entities;

/// <summary>Imagen en su almacenamiento; <c>SubidaEl</c> es null si se subió antes de que se guardara la fecha.</summary>
public sealed record ImagenGuardada(string Clave, DateTimeOffset? SubidaEl);
