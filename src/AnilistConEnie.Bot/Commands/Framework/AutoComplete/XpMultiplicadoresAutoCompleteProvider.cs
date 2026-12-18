using System.Globalization;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Commands.Framework.AutoComplete;

public class XpMultiplicadoresAutoCompleteProvider : IAutoCompleteProvider
{
    public async ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        IXpMultiplicadoresRepository repository = context.ServiceProvider.GetRequiredService<IXpMultiplicadoresRepository>();
        List<MultiplicadorXp> multiplicadores = await repository.ObtenerNoTerminados(DateTime.UtcNow);

        return multiplicadores
            .Take(25)
            .Select(x => new DiscordAutoCompleteChoice(Describir(x), x.Id.ToString(CultureInfo.InvariantCulture)));
    }

    private static string Describir(MultiplicadorXp multiplicador) =>
        $"#{multiplicador.Id} · x{multiplicador.Multiplicador.ToString("0.##", CultureInfo.InvariantCulture)} · " +
        $"{RelojServidor.EnHoraLocal(multiplicador.Desde):dd/MM/yyyy HH:mm} → {RelojServidor.EnHoraLocal(multiplicador.Hasta):dd/MM/yyyy HH:mm}";
}
