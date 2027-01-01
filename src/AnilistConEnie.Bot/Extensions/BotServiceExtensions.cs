using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.Scheduling.Tasks;
using AnilistConEnie.Bot.Services.State;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Extensions;

public static class BotServiceExtensions
{
    public static IServiceCollection AddBotServices(this IServiceCollection services, bool aniversarioHabilitado)
    {
        // Estado en memoria del bot, separado por responsabilidad
        services.AddSingleton<EmoteModeState>();
        services.AddSingleton<TriggersState>();
        services.AddSingleton<MemberActivityState>();
        services.AddSingleton<InviteLinkState>();
        services.AddSingleton<HackedAccountState>();
        services.AddSingleton<XpState>();
        services.AddSingleton<BoluditosState>();
        services.AddSingleton<ConfessionsState>();
        services.AddSingleton<ChallengePostsState>();
        services.AddSingleton<FechaEntradaState>();
        services.AddSingleton<ResolucionesState>();
        services.AddSingleton<VinculacionAnilistState>();

        // Helpers
        services.AddSingleton<RangoRoles>();
        services.AddSingleton<RelojPais>();
        services.AddSingleton<DiscordLogService>();
        services.AddSingleton<AnilistService>();
        services.AddSingleton<VinculacionAnilistWeb>();
        services.AddSingleton<GuildMaintenanceService>();
        services.AddSingleton<GrinchService>();
        services.AddSingleton<BoostService>();
        services.AddSingleton<UltimoMensajeService>();
        services.AddSingleton<StarboardArmador>();
        services.AddSingleton<StarboardService>();
        services.AddSingleton<FunService>();
        services.AddSingleton<XpRankService>();
        services.AddSingleton<ChallengesUsuarioService>();
        services.AddSingleton<BadgesPublicador>();
        services.AddSingleton<ChallengeEditorPanel>();
        services.AddSingleton<TriggerEditorPanel>();

        // HttpClient para descargas de imágenes y APIs externas (horóscopo, traducción)
        services.AddHttpClient();

        // Servicio principal (hosted service)
        services.AddSingleton<DiscordBotService>();
        services.AddHostedService(sp => sp.GetRequiredService<DiscordBotService>());

        // Tareas programadas (corren en paralelo al procesamiento de comandos)
        services.AddHostedService<MinuteScheduledService>();
        services.AddHostedService<HourlyScheduledService>();
        services.AddHostedService<DailyScheduledService>();
        services.AddHostedService<GatewayWatchdogService>();

        if (aniversarioHabilitado)
        {
            services.AddSingleton<AniversarioService>();
            services.AddHostedService(sp => sp.GetRequiredService<AniversarioService>());
        }

#if !DEBUG
        // El backup de la base es del bot desplegado: en debug no corre ni se pide su configuración.
        services.AddHostedService<BackupScheduledService>();
#endif

        return services;
    }
}
