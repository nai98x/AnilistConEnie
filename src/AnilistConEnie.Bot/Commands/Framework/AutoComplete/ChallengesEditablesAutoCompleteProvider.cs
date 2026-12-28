using System.Globalization;
using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Commands.Framework.AutoComplete;

/// <summary>
/// Challenges que completó el usuario ya elegido en el mismo comando y cuyos badges se pueden corregir. Sin
/// usuario elegido no ofrece opciones.
/// </summary>
public class ChallengesEditablesAutoCompleteProvider : IAutoCompleteProvider
{
    public async ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        string? usuario = context.Options.FirstOrDefault(x => x.Type is DiscordApplicationCommandOptionType.User)?.RawValue;
        if (!ulong.TryParse(usuario, NumberStyles.None, CultureInfo.InvariantCulture, out ulong userId)) return [];

        IChallengesRepository challengesRepository = context.ServiceProvider.GetRequiredService<IChallengesRepository>();
        List<UsuarioChallenge> completados = await challengesRepository.GetChallengesUsuario(userId);
        List<UsuarioBadge> badges = await challengesRepository.GetBadgesUsuario(userId);

        return ChallengesAutoCompleteProvider.Opciones(ChallengeBadges.Editables(completados, badges), context.UserInput);
    }
}
