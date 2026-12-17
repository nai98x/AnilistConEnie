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
/// Autocompleta los badges (por posición y URL) del challenge elegido en la opción "challenge" del mismo comando.
/// </summary>
public class ChallengeBadgesAutoCompleteProvider : IAutoCompleteProvider
{
    private const string OpcionChallenge = "challenge";

    public async ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        string? challenge = BuscarOpcion(context.Options, OpcionChallenge);
        if (string.IsNullOrEmpty(challenge)) return [];

        IChallengesRepository challengesRepository = context.ServiceProvider.GetRequiredService<IChallengesRepository>();
        List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge);

        string valor = context.UserInput?.ToLowerInvariant() ?? string.Empty;

        return badges
            .Select((x, i) => (Etiqueta: Recortar($"{ChallengeBadges.Etiqueta(i)}: {x.Url}"), x.Id))
            .Where(x => x.Etiqueta.ToLowerInvariant().Contains(valor))
            .Take(25)
            .Select(x => new DiscordAutoCompleteChoice(x.Etiqueta, x.Id.ToString(CultureInfo.InvariantCulture)))
            .ToList();
    }

    private const int LargoMaximoEtiqueta = 100;

    private static string Recortar(string texto) =>
        texto.Length <= LargoMaximoEtiqueta ? texto : $"{texto[..(LargoMaximoEtiqueta - 1)]}…";

    private static string? BuscarOpcion(IEnumerable<DiscordInteractionDataOption>? opciones, string nombre)
    {
        foreach (DiscordInteractionDataOption opcion in opciones ?? [])
        {
            if (string.Equals(opcion.Name, nombre, StringComparison.OrdinalIgnoreCase) && opcion.RawValue is not null)
                return opcion.RawValue;

            if (BuscarOpcion(opcion.Options, nombre) is { } anidada)
                return anidada;
        }

        return null;
    }
}
