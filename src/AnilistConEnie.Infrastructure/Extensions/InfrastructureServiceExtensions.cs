using AnilistConEnie.Infrastructure.Anilist;
using AnilistConEnie.Infrastructure.Charts;
using AnilistConEnie.Infrastructure.Database;
using AnilistConEnie.Infrastructure.Firebase;
using AnilistConEnie.Infrastructure.Repositories;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Infrastructure.Extensions;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string firebaseCredentialsDir, string dbConnectionString, string yumikoConnectionString, AnilistOAuthCredenciales anilistOAuth)
    {
        services.AddSingleton(new FirebaseService(firebaseCredentialsDir));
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

        // Base de Yumiko: el vínculo de AniList se espeja ahí (otra base, otro rol).
        services.AddSingleton<IYumikoRepository, YumikoRepository>();

        // Firebase: Storage (subir imágenes).
        services.AddSingleton<IFirebaseRepository, FirebaseRepository>();

        // Cliente de AniList: el executor (que posee el GraphQLHttpClient) y el cliente de alto
        // nivel son singletons para reutilizar la conexión HTTP entre todas las consultas.
        services.AddSingleton<AnilistGraphQLExecutor>();
        services.AddSingleton<IAnilistClient, AnilistClient>();

        services.AddSingleton(anilistOAuth);
        services.AddHttpClient<IAnilistOAuthClient, AnilistOAuthClient>(http => http.Timeout = TimeSpan.FromSeconds(30));

        // Renderer de charts local (ScottPlot/SkiaSharp).
        services.AddSingleton<IChartRenderer, ScottPlotChartRenderer>();

        return services;
    }
}
