using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Commands.Framework.AutoComplete;

public class ChallengesAutoCompleteProvider : IAutoCompleteProvider
{
    // Discord rechaza la respuesta completa si una opción supera los 100 caracteres.
    private const int MaxOpcion = 100;

    public async ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        IChallengesRepository challengesRepository = context.ServiceProvider.GetRequiredService<IChallengesRepository>();
        List<Challenge> challenges = await challengesRepository.GetLista();

        string valor = context.UserInput?.ToString() ?? string.Empty;

        return challenges
            .Where(x => x.Nombre.Length <= MaxOpcion && x.Nombre.Contains(valor, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.Nombre.StartsWith(valor, StringComparison.OrdinalIgnoreCase))
            .Take(25)
            .Select(x => new DiscordAutoCompleteChoice(x.Nombre, x.Nombre));
    }
}
