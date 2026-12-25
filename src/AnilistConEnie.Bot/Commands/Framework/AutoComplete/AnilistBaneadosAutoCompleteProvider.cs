using System.Globalization;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Commands.Framework.AutoComplete;

public class AnilistBaneadosAutoCompleteProvider : IAutoCompleteProvider
{
    public async ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        IAnilistBaneadosRepository repository = context.ServiceProvider.GetRequiredService<IAnilistBaneadosRepository>();
        List<UsuarioAnilistBaneado> baneados = await repository.GetLista();

        string valor = context.UserInput?.ToString() ?? string.Empty;

        return baneados
            .OrderBy(x => x.AnilistUserId)
            .Select(x => x.AnilistUserId.ToString(CultureInfo.InvariantCulture))
            .Where(x => x.Contains(valor, StringComparison.Ordinal))
            .Take(25)
            .Select(x => new DiscordAutoCompleteChoice($"AniList #{x}", x));
    }
}
