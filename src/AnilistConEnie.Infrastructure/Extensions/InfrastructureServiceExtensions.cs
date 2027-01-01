using AnilistConEnie.Infrastructure.Anilist;
using AnilistConEnie.Infrastructure.Aniversario;
using AnilistConEnie.Infrastructure.Charts;
using AnilistConEnie.Infrastructure.Cloudflare;
using AnilistConEnie.Infrastructure.Database;
using AnilistConEnie.Infrastructure.Repositories;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Infrastructure.Extensions;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string dbConnectionString, string yumikoConnectionString, AnilistOAuthCredenciales anilistOAuth, CloudflareKvCredenciales cloudflareKv, AniversarioCredenciales? aniversario)
    {
        services.AddSingleton(new DbConnectionFactory(dbConnectionString));
        services.AddSingleton(new YumikoDbConnectionFactory(yumikoConnectionString));
        services.AddSingleton<IUsuariosRepository, UsuariosRepository>();
        services.AddSingleton<IXpUsuariosRepository, XpUsuariosRepository>();
        services.AddSingleton<IXpDiarioRepository, XpDiarioRepository>();
        services.AddSingleton<IMensajesDiariosRepository, MensajesDiariosRepository>();
        services.AddSingleton<IChallengesRepository, ChallengesRepository>();
        services.AddSingleton<ITriggersRepository, TriggersRepository>();
        services.AddSingleton<IXpMultiplicadoresRepository, XpMultiplicadoresRepository>();
        services.AddSingleton<IGrinchRepository, GrinchRepository>();
        services.AddSingleton<IPremiosRepository, PremiosRepository>();
        services.AddSingleton<IAnilistBaneadosRepository, AnilistBaneadosRepository>();
        services.AddSingleton<IAnilistApprovalRepository, AnilistApprovalRepository>();
        services.AddSingleton<IIntercambiosRepostRepository, IntercambiosRepostRepository>();
        services.AddSingleton<ITeiouCooldownRepository, TeiouCooldownRepository>();
        services.AddSingleton<ISubidasImagenRepository, SubidasImagenRepository>();
        services.AddSingleton<INicknamesPermanentesRepository, NicknamesPermanentesRepository>();
        services.AddSingleton<IStarboardRepository, StarboardRepository>();

        // Base de Yumiko: el vínculo de AniList se espeja ahí (otra base, otro rol).
        services.AddSingleton<IYumikoRepository, YumikoRepository>();

        // Cliente de AniList: el executor (que posee el GraphQLHttpClient) y el cliente de alto
        // nivel son singletons para reutilizar la conexión HTTP entre todas las consultas.
        services.AddSingleton<AnilistGraphQLExecutor>();
        services.AddSingleton<IAnilistClient, AnilistClient>();

        services.AddSingleton(anilistOAuth);
        services.AddHttpClient<IAnilistOAuthClient, AnilistOAuthClient>(http => http.Timeout = TimeSpan.FromSeconds(30));

        // Imágenes de los badges de challenges y de /imagenes: Workers KV de Cloudflare.
        services.AddSingleton(cloudflareKv);
        services.AddHttpClient<IBadgesStorage, CloudflareBadgesStorage>(http => http.Timeout = TimeSpan.FromSeconds(60));
        services.AddHttpClient<IImagenesUsuariosStorage, CloudflareImagenesUsuariosStorage>(http => http.Timeout = TimeSpan.FromSeconds(60));

        // Sitio del aniversario (externo): sin redirecciones, para no reenviar el secreto a otro destino.
        if (aniversario is not null)
        {
            services.AddSingleton(aniversario);
            services.AddSingleton<IAniversarioParticipantesRepository, AniversarioParticipantesRepository>();
            services.AddHttpClient<IAniversarioClient, AniversarioClient>(http =>
                {
                    http.Timeout = TimeSpan.FromSeconds(10);
                    http.MaxResponseContentBufferSize = 16 * 1024;
                })
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        }

        // Renderer de charts local (ScottPlot/SkiaSharp).
        services.AddSingleton<IChartRenderer, ScottPlotChartRenderer>();

        return services;
    }
}
