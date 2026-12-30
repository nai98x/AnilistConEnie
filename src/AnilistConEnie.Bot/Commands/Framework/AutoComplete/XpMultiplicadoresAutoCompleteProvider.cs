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

public class XpMultiplicadoresAutoCompleteProvider : IAutoCompleteProvider
{
    public async ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        // DSharpPlus no corre los checks del comando al autocompletar.
        BotConfiguration config = context.ServiceProvider.GetRequiredService<BotConfiguration>();
        if (context.User.Id != config.OwnerId) return [];

        IXpMultiplicadoresRepository repository = context.ServiceProvider.GetRequiredService<IXpMultiplicadoresRepository>();
        List<MultiplicadorXp> multiplicadores = await repository.ObtenerNoTerminados(DateTime.UtcNow);

        string valor = context.UserInput?.ToString() ?? string.Empty;

        return multiplicadores
            .Select(x => (x.Id, Descripcion: Describir(x, context.Guild)))
            .Where(x => x.Descripcion.Contains(valor, StringComparison.OrdinalIgnoreCase))
            .Take(25)
            .Select(x => new DiscordAutoCompleteChoice(x.Descripcion, x.Id.ToString(CultureInfo.InvariantCulture)));
    }

    private static string Describir(MultiplicadorXp multiplicador, DiscordGuild? guild) =>
        $"#{multiplicador.Id} · x{multiplicador.Multiplicador.ToString("0.##", CultureInfo.InvariantCulture)} · " +
        $"{RelojServidor.EnHoraLocal(multiplicador.Desde):dd/MM/yyyy HH:mm} → {RelojServidor.EnHoraLocal(multiplicador.Hasta):dd/MM/yyyy HH:mm}" +
        DescribirUsuario(multiplicador.UserId, guild);

    private static string DescribirUsuario(long? userId, DiscordGuild? guild)
    {
        if (userId is not { } id)
            return "";

        return guild is not null && guild.Members.TryGetValue((ulong)id, out DiscordMember? member)
            ? $" · {member.Username}"
            : $" · {id}";
    }
}
