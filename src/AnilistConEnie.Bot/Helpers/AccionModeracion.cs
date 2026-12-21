using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

public record AccionModeracion(string Titulo, DiscordColor Color, bool EsSancion, params string[] Detalles);
