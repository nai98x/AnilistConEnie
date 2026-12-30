using System.Globalization;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Commands.Framework.AutoComplete;

public class GrinchEventosAutoCompleteProvider : IAutoCompleteProvider
{
    public async ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        // DSharpPlus no corre los checks del comando al autocompletar.
        BotConfiguration config = context.ServiceProvider.GetRequiredService<BotConfiguration>();
        if (context.User.Id != config.OwnerId) return [];

        IGrinchRepository repository = context.ServiceProvider.GetRequiredService<IGrinchRepository>();
        List<GrinchEvento> eventos = await repository.ObtenerEventosNoTerminados(DateOnly.FromDateTime(RelojServidor.Hoy));

        return eventos
            .Take(25)
            .Select(x => new DiscordAutoCompleteChoice(
                $"#{x.Id} · x{x.Multiplicador.ToString("0.##", CultureInfo.InvariantCulture)} · {x.Desde:dd/MM/yyyy} → {x.Hasta:dd/MM/yyyy}", x.Id.ToString(CultureInfo.InvariantCulture)));
    }
}
