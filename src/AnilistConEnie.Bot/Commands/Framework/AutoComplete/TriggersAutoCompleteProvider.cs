using AnilistConEnie.Bot.Services.State;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Commands.Framework.AutoComplete;

public class TriggersAutoCompleteProvider : IAutoCompleteProvider
{
    // Discord rechaza la respuesta completa si una opción supera los 100 caracteres, y hay triggers viejos sin límite.
    private const int MaxOpcion = 100;

    public ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        TriggersState triggersState = context.ServiceProvider.GetRequiredService<TriggersState>();

        string valor = context.UserInput?.ToString() ?? string.Empty;

        IEnumerable<DiscordAutoCompleteChoice> choices = triggersState.GetActiveTriggers().Keys
            .Where(x => x.Length <= MaxOpcion && x.Contains(valor, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.StartsWith(valor, StringComparison.OrdinalIgnoreCase))
            .ThenBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Take(25)
            .Select(x => new DiscordAutoCompleteChoice(x, x))
            .ToList();

        return ValueTask.FromResult(choices);
    }
}
