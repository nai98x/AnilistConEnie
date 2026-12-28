namespace AnilistConEnie.Domain.Entities;

/// <summary>Identifica un aviso al sitio del aniversario: con el id descarta repetidos y con la fecha, los que llegan tarde.</summary>
public sealed record EventoAniversario(string Id, DateTimeOffset Fecha);
