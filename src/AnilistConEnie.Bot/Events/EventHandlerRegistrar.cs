using AnilistConEnie.Bot.Events.Handlers;
using AnilistConEnie.Bot.Observabilidad;
using DSharpPlus;
using DSharpPlus.EventArgs;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Events;

public static class EventHandlerRegistrar
{
    public static IServiceCollection AddDiscordEventHandlers(this IServiceCollection services, bool aniversarioHabilitado)
    {
        services.AddSingleton<GuildDownloadCompletedHandler>();
        services.AddSingleton<MessageCreatedHandler>();
        services.AddSingleton<MessageUpdatedHandler>();
        services.AddSingleton<MessageDeletedHandler>();
        services.AddSingleton<MessageReactionAddedHandler>();
        services.AddSingleton<MessageReactionRemovedHandler>();
        services.AddSingleton<ComponentInteractionHandler>();
        services.AddSingleton<GuildMemberAddedHandler>();
        services.AddSingleton<GuildMemberRemovedHandler>();
        services.AddSingleton<GuildAuditLogCreatedHandler>();
        services.AddSingleton<SessionCreatedHandler>();
        services.AddSingleton<ZombiedHandler>();
        if (aniversarioHabilitado)
            services.AddSingleton<AniversarioMiembrosHandler>();
        return services;
    }

    // La resolución de cada handler se difiere al momento en que se dispara el evento, vía
    // c.ServiceProvider (el contenedor del Host, que comparte el DiscordClient). Esto evita el ciclo
    // DiscordClient -> Handler -> DiscordBotService -> DiscordClient en el arranque,
    // permitiendo que los handlers inyecten DiscordBotService y los servicios de estado por constructor.
    public static EventHandlingBuilder BindEventHandlers(this EventHandlingBuilder builder, bool aniversarioHabilitado)
    {
        if (aniversarioHabilitado)
        {
            builder
                .HandleGuildMemberUpdated((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<AniversarioMiembrosHandler>().Handle(c, e)))
                .HandleGuildMemberRemoved((c, e) => c.ServiceProvider.GetRequiredService<AniversarioMiembrosHandler>().Handle(c, e));
        }

        return builder
            .HandleGuildDownloadCompleted((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<GuildDownloadCompletedHandler>().Handle(c, e)))
            .HandleMessageCreated((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<MessageCreatedHandler>().Handle(c, e)))
            .HandleMessageUpdated((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<MessageUpdatedHandler>().Handle(c, e)))
            .HandleMessageDeleted((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<MessageDeletedHandler>().Handle(c, e)))
            .HandleMessageReactionAdded((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<MessageReactionAddedHandler>().Handle(c, e)))
            .HandleMessageReactionRemoved((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<MessageReactionRemovedHandler>().Handle(c, e)))
            .HandleComponentInteractionCreated((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<ComponentInteractionHandler>().Handle(c, e)))
            .HandleGuildMemberAdded((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<GuildMemberAddedHandler>().Handle(c, e)))
            .HandleGuildMemberRemoved((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<GuildMemberRemovedHandler>().Handle(c, e)))
            .HandleGuildAuditLogCreated((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<GuildAuditLogCreatedHandler>().Handle(c, e)))
            .HandleSessionCreated((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<SessionCreatedHandler>().Handle(c, e)))
            .HandleZombied((c, e) => Trazar(e, () => c.ServiceProvider.GetRequiredService<ZombiedHandler>().Handle(c, e)));
    }

    private static Task Trazar<TArgs>(TArgs _, Func<Task> handle) where TArgs : DiscordEventArgs =>
        Telemetria.TrazarEventoAsync(NombreEvento<TArgs>.Valor, handle);

    private static class NombreEvento<TArgs>
    {
        public static readonly string Valor = typeof(TArgs).Name.Replace("EventArgs", "");
    }
}
