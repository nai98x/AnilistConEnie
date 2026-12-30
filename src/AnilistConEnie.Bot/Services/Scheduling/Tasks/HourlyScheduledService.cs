using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using DSharpPlus;
using DSharpPlus.Entities;
using Microsoft.Extensions.Logging;

namespace AnilistConEnie.Bot.Services.Scheduling.Tasks;

public class HourlyScheduledService(
    ILogger<HourlyScheduledService> logger,
    DiscordClient client,
    BotConfiguration config,
    DiscordBotService discordBotService,
    GuildMaintenanceService guildMaintenanceService)
    : CronBackgroundService(discordBotService, logger)
{
    protected override string CronExpression => "0 * * * *";

    protected override async Task DoWorkAsync(CancellationToken cancellationToken)
    {
        if (!Inicializado || !client.Guilds.TryGetValue(config.GuildId, out DiscordGuild? guild))
            return;

        await guildMaintenanceService.ManageBirthdayRole(guild);
        await guildMaintenanceService.ManageAniversaries(guild);
        await guildMaintenanceService.ManageUnlinkedAccounts(client);
    }
}
