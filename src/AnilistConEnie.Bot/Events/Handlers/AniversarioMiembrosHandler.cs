using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Services;
using DSharpPlus;
using DSharpPlus.EventArgs;

namespace AnilistConEnie.Bot.Events.Handlers;

public class AniversarioMiembrosHandler(AniversarioService aniversarioService, BotConfiguration config)
{
    public Task Handle(DiscordClient client, GuildMemberUpdatedEventArgs args)
    {
        if (args.Guild.Id == config.GuildId && !args.MemberAfter.IsBot)
            aniversarioService.MiembroActualizado(args.MemberAfter);
        return Task.CompletedTask;
    }

    public Task Handle(DiscordClient client, GuildMemberRemovedEventArgs args)
    {
        if (args.Guild.Id == config.GuildId && !args.Member.IsBot)
            aniversarioService.MiembroSalio(args.Guild.Id, args.Member.Id);
        return Task.CompletedTask;
    }
}
