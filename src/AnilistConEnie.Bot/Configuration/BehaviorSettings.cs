using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Configuration;

public record AntiSpamSettings
{
    public required int CanalesDistintos { get; init; }
    public required double VentanaMinutos { get; init; }
    public required int MuteMinutos { get; init; }

    public static AntiSpamSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("AntiSpam");
        return new AntiSpamSettings
        {
            CanalesDistintos = section.RequireInt("CanalesDistintos"),
            VentanaMinutos = section.RequireDouble("VentanaMinutos"),
            MuteMinutos = section.RequireInt("MuteMinutos"),
        };
    }
}

public record LimpiezaMiembrosSettings
{
    public required int InactividadMeses { get; init; }
    public required int RolInactivoMeses { get; init; }
    public required long XpMinimoInactivo { get; init; }
    public required int GraciaNoVinculadoDias { get; init; }
    public required int CuentaNuevaMeses { get; init; }

    public static LimpiezaMiembrosSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("LimpiezaMiembros");
        return new LimpiezaMiembrosSettings
        {
            InactividadMeses = section.RequireInt("InactividadMeses"),
            RolInactivoMeses = section.RequireInt("RolInactivoMeses"),
            XpMinimoInactivo = section.RequireLong("XpMinimoInactivo"),
            GraciaNoVinculadoDias = section.RequireInt("GraciaNoVinculadoDias"),
            CuentaNuevaMeses = section.RequireInt("CuentaNuevaMeses"),
        };
    }
}

public record CooldownsSettings
{
    public required int InvitePermisoMinutos { get; init; }
    public required int TeiouApodoHoras { get; init; }

    public static CooldownsSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Cooldowns");
        return new CooldownsSettings
        {
            InvitePermisoMinutos = section.RequireInt("InvitePermisoMinutos"),
            TeiouApodoHoras = section.RequireInt("TeiouApodoHoras"),
        };
    }
}

public record XpSettings
{
    public required int MinPorMensaje { get; init; }
    public required int MaxPorMensaje { get; init; }
    public required int MinBooster { get; init; }
    public required int MaxBooster { get; init; }
    public required int CooldownSegundos { get; init; }
    public required int MinimoPalabras { get; init; }
    public required int MultiplicadorAntiguedadMinimaMeses { get; init; }
    public required int ToleranciaCapturaDias { get; init; }
    public required int PromedioMensualMesesMinimos { get; init; }
    public required int PromedioMensualDiasMinimos { get; init; }

    public static XpSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Xp");
        return new XpSettings
        {
            MinPorMensaje = section.RequireInt("MinPorMensaje"),
            MaxPorMensaje = section.RequireInt("MaxPorMensaje"),
            MinBooster = section.RequireInt("MinBooster"),
            MaxBooster = section.RequireInt("MaxBooster"),
            CooldownSegundos = section.RequireInt("CooldownSegundos"),
            MinimoPalabras = section.RequireInt("MinimoPalabras"),
            MultiplicadorAntiguedadMinimaMeses = section.RequireInt("MultiplicadorAntiguedadMinimaMeses"),
            ToleranciaCapturaDias = section.RequireInt("ToleranciaCapturaDias"),
            PromedioMensualMesesMinimos = section.RequireInt("PromedioMensualMesesMinimos"),
            PromedioMensualDiasMinimos = section.RequireInt("PromedioMensualDiasMinimos"),
        };
    }
}

public record MensajesDiariosSettings
{
    public required int DiasRetencion { get; init; }
    public required int RolActivoVentanaDias { get; init; }
    public required int RolActivoMasDeMensajes { get; init; }
    public required int RolActivoMinimoFueraDelCanalPrincipal { get; init; }
    public required int RolActivoMinimoDias { get; init; }
    public required int RolActivoAntiguedadMinimaMeses { get; init; }

    public static MensajesDiariosSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("MensajesDiarios");
        MensajesDiariosSettings settings = new()
        {
            DiasRetencion = section.RequireInt("DiasRetencion"),
            RolActivoVentanaDias = section.RequireInt("RolActivoVentanaDias"),
            RolActivoMasDeMensajes = section.RequireInt("RolActivoMasDeMensajes"),
            RolActivoMinimoFueraDelCanalPrincipal = section.RequireInt("RolActivoMinimoFueraDelCanalPrincipal"),
            RolActivoMinimoDias = section.RequireInt("RolActivoMinimoDias"),
            RolActivoAntiguedadMinimaMeses = section.RequireInt("RolActivoAntiguedadMinimaMeses"),
        };

        if (settings.RolActivoVentanaDias > settings.DiasRetencion)
            throw new InvalidOperationException($"{section.Path}:RolActivoVentanaDias no puede superar a DiasRetencion: la ventana del rol se calcula sobre los días retenidos");

        return settings;
    }
}

public record ConfesionesSettings
{
    public required int PorcentajePorReaccion { get; init; }

    public static ConfesionesSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Confesiones");
        return new ConfesionesSettings
        {
            PorcentajePorReaccion = section.RequireInt("PorcentajePorReaccion"),
        };
    }
}

public record SubirImagenSettings
{
    public required string UrlBase { get; init; }
    public required int LadoMaximo { get; init; }
    public required int CalidadWebp { get; init; }
    public required long MaxTamanoBytes { get; init; }
    public required int CooldownMinutos { get; init; }
    public required int MaxPorDia { get; init; }

    public static SubirImagenSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("SubirImagen");
        return new SubirImagenSettings
        {
            UrlBase = section.RequireUrl("UrlBase"),
            LadoMaximo = section.RequireInt("LadoMaximo"),
            CalidadWebp = section.RequireInt("CalidadWebp"),
            MaxTamanoBytes = section.RequireLong("MaxTamanoBytes"),
            CooldownMinutos = section.RequireInt("CooldownMinutos"),
            MaxPorDia = section.RequireInt("MaxPorDia"),
        };
    }
}

public record DespedidaSettings
{
    public required int EsperaIndexadoSegundos { get; init; }
    public required int TimeoutBusquedaSegundos { get; init; }
    public required int PaginasBusqueda { get; init; }
    public required int LargoMaximoCita { get; init; }

    public static DespedidaSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Despedida");
        return new DespedidaSettings
        {
            EsperaIndexadoSegundos = section.RequireInt("EsperaIndexadoSegundos"),
            TimeoutBusquedaSegundos = section.RequireInt("TimeoutBusquedaSegundos"),
            PaginasBusqueda = section.RequireInt("PaginasBusqueda"),
            LargoMaximoCita = section.RequireInt("LargoMaximoCita"),
        };
    }
}

public record StarboardSettings
{
    public required int EstrellasMinimas { get; init; }
    public required bool ContarEstrellaDelAutor { get; init; }
    public required int LargoMaximoRespondido { get; init; }
    public required int MensajesEnTop { get; init; }

    public static StarboardSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Starboard");
        return new StarboardSettings
        {
            EstrellasMinimas = section.RequireInt("EstrellasMinimas"),
            ContarEstrellaDelAutor = section.RequireBool("ContarEstrellaDelAutor"),
            LargoMaximoRespondido = section.RequireInt("LargoMaximoRespondido"),
            MensajesEnTop = section.RequireInt("MensajesEnTop"),
        };
    }
}

public record BadgesSettings
{
    public required string UrlBase { get; init; }
    public required long MaxTamanoBytes { get; init; }

    public static BadgesSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Badges");
        return new BadgesSettings
        {
            UrlBase = section.RequireUrl("UrlBase"),
            MaxTamanoBytes = section.RequireLong("MaxTamanoBytes"),
        };
    }
}

public record GrinchSettings
{
    public required int TamanoPool { get; init; }
    public required string ImagenUrl { get; init; }

    public static GrinchSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Grinch");
        return new GrinchSettings
        {
            TamanoPool = section.RequireInt("TamanoPool"),
            ImagenUrl = section["ImagenUrl"] ?? string.Empty,
        };
    }
}

public record TraduccionSettings
{
    public required string Url { get; init; }

    public static TraduccionSettings FromConfiguration(IConfiguration configuration)
    {
        string? url = configuration["Traduccion:Url"];
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException("Configuración faltante o inválida en appsettings.json: Traduccion:Url");
        return new TraduccionSettings { Url = url };
    }
}

public record LogsSettings
{
    public required long TamanoArchivoBytes { get; init; }
    public required int ArchivosRetenidos { get; init; }

    public static LogsSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Logs");
        return new LogsSettings
        {
            TamanoArchivoBytes = section.RequireLong("TamanoArchivoBytes"),
            ArchivosRetenidos = section.RequireInt("ArchivosRetenidos"),
        };
    }
}

// La ruta no va en appsettings.json (repo público): se pasa por variable de entorno
// Backups__RutaEstado, igual que la connection string.
public record BackupsSettings
{
    public required string RutaEstado { get; init; }

    public static BackupsSettings FromConfiguration(IConfiguration configuration)
    {
        string? ruta = configuration["Backups:RutaEstado"];
        if (string.IsNullOrWhiteSpace(ruta))
            throw new InvalidOperationException("'Backups:RutaEstado' es obligatoria en release: configurala via variable de entorno Backups__RutaEstado");
        return new BackupsSettings { RutaEstado = ruta };
    }
}

public record ImagenesSettings
{
    public required string Logo { get; init; }
    public required string Bienvenida { get; init; }
    public required string Despedida { get; init; }
    public required string SubidaRango { get; init; }
    public required string Cumple { get; init; }
    public required string Aniversario { get; init; }
    public required string BotIniciando { get; init; }
    public required string Pdd { get; init; }
    public required string Boludito { get; init; }
    public required IReadOnlyList<string> Confesiones { get; init; }

    public static ImagenesSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Imagenes");
        return new ImagenesSettings
        {
            Logo = section.RequireUrl("Logo"),
            Bienvenida = section.RequireUrl("Bienvenida"),
            Despedida = section.RequireUrl("Despedida"),
            SubidaRango = section.RequireUrl("SubidaRango"),
            Cumple = section.RequireUrl("Cumple"),
            Aniversario = section.RequireUrl("Aniversario"),
            BotIniciando = section.RequireUrl("BotIniciando"),
            Pdd = section.RequireUrl("Pdd"),
            Boludito = section.RequireUrl("Boludito"),
            Confesiones = section.RequireUrls("Confesiones"),
        };
    }
}

public record EnlacesSettings
{
    public required string FormularioPdd { get; init; }
    public required string FormularioHoroscopo { get; init; }
    public required string ApiHoroscopo { get; init; }
    public required string ApiFloridaMan { get; init; }
    public required string ApiCloudflare { get; init; }
    public required string ApiDiscord { get; init; }

    public static EnlacesSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Enlaces");
        return new EnlacesSettings
        {
            FormularioPdd = section.RequireUrl("FormularioPdd"),
            FormularioHoroscopo = section.RequireUrl("FormularioHoroscopo"),
            ApiHoroscopo = section.RequireUrl("ApiHoroscopo"),
            ApiFloridaMan = section.RequireUrl("ApiFloridaMan"),
            ApiCloudflare = section.RequireUrl("ApiCloudflare"),
            ApiDiscord = section.RequireUrl("ApiDiscord"),
        };
    }
}

// La redirect URI no va en appsettings.json (repo público): se pasa por variable de entorno
// VinculacionAnilist__RedirectUri, igual que el client secret.
public record VinculacionAnilistSettings
{
    // Discord deja editar la respuesta de una interacción solo durante 15 minutos.
    private const int ValidezMaximaMinutos = 14;

    public required int ClientId { get; init; }
    public required Uri RedirectUri { get; init; }
    public required int PuertoLocal { get; init; }
    public required int ValidezEnlaceMinutos { get; init; }

    public static VinculacionAnilistSettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("VinculacionAnilist");

        if (!Uri.TryCreate(section["RedirectUri"], UriKind.Absolute, out Uri? redirectUri) || (redirectUri.Scheme != Uri.UriSchemeHttps && !redirectUri.IsLoopback))
            throw new InvalidOperationException("'VinculacionAnilist:RedirectUri' es obligatoria y debe ser una URL https (o http en localhost): configurala via User Secrets (local) o variable de entorno VinculacionAnilist__RedirectUri (servidor)");

        VinculacionAnilistSettings settings = new()
        {
            ClientId = section.RequireInt("ClientId"),
            RedirectUri = redirectUri,
            PuertoLocal = section.RequireInt("PuertoLocal"),
            ValidezEnlaceMinutos = section.RequireInt("ValidezEnlaceMinutos"),
        };

        if (settings.ClientId <= 0)
            throw new InvalidOperationException($"{section.Path}:ClientId debe ser el id del cliente de AniList configurado con la redirect URI");

        if (settings.ValidezEnlaceMinutos is < 1 or > ValidezMaximaMinutos)
            throw new InvalidOperationException($"{section.Path}:ValidezEnlaceMinutos debe estar entre 1 y {ValidezMaximaMinutos}");

        return settings;
    }
}

/// <summary>Gateway health watchdog.</summary>
/// <param name="WatchdogSilenceTimeout">
/// Time without receiving any gateway event after which the process is stopped to be restarted.
/// </param>
public record GatewaySettings(TimeSpan WatchdogCheckInterval, TimeSpan WatchdogSilenceTimeout)
{
    public static GatewaySettings FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("Gateway");
        return new GatewaySettings(
            TimeSpan.FromSeconds(section.GetValue<int?>("WatchdogCheckIntervaloSegundos") ?? 30),
            TimeSpan.FromSeconds(section.GetValue<int?>("WatchdogSilencioTimeoutSegundos") ?? 300));
    }
}

internal static class SettingsBindingExtensions
{
    public static bool RequireBool(this IConfigurationSection section, string key)
    {
        if (!bool.TryParse(section[key], out bool value))
            throw new InvalidOperationException($"Configuración faltante o inválida en appsettings.json: {section.Path}:{key}");
        return value;
    }

    public static int RequireInt(this IConfigurationSection section, string key)
    {
        string? raw = section[key];
        if (string.IsNullOrEmpty(raw) || !int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
            throw new InvalidOperationException($"Configuración faltante o inválida en appsettings.json: {section.Path}:{key}");
        return value;
    }

    public static long RequireLong(this IConfigurationSection section, string key)
    {
        string? raw = section[key];
        if (string.IsNullOrEmpty(raw) || !long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value))
            throw new InvalidOperationException($"Configuración faltante o inválida en appsettings.json: {section.Path}:{key}");
        return value;
    }

    public static double RequireDouble(this IConfigurationSection section, string key)
    {
        string? raw = section[key];
        if (string.IsNullOrEmpty(raw) || !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            throw new InvalidOperationException($"Configuración faltante o inválida en appsettings.json: {section.Path}:{key}");
        return value;
    }

    public static string RequireUrl(this IConfigurationSection section, string key)
    {
        string? raw = section[key];
        if (!Uri.TryCreate(raw, UriKind.Absolute, out Uri? url) || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
            throw new InvalidOperationException($"Configuración faltante o inválida en appsettings.json: {section.Path}:{key}");
        return raw;
    }

    public static IReadOnlyList<string> RequireUrls(this IConfigurationSection section, string key)
    {
        IConfigurationSection lista = section.GetSection(key);
        List<string> urls = lista.GetChildren().Select(x => lista.RequireUrl(x.Key)).ToList();
        if (urls.Count == 0)
            throw new InvalidOperationException($"Configuración faltante o inválida en appsettings.json: {section.Path}:{key}");
        return urls;
    }
}

public static class BehaviorSettingsExtensions
{
    public static IServiceCollection AddBehaviorSettings(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddSingleton(AntiSpamSettings.FromConfiguration(configuration))
            .AddSingleton(LimpiezaMiembrosSettings.FromConfiguration(configuration))
            .AddSingleton(CooldownsSettings.FromConfiguration(configuration))
            .AddSingleton(XpSettings.FromConfiguration(configuration))
            .AddSingleton(MensajesDiariosSettings.FromConfiguration(configuration))
            .AddSingleton(ConfesionesSettings.FromConfiguration(configuration))
            .AddSingleton(SubirImagenSettings.FromConfiguration(configuration))
            .AddSingleton(BadgesSettings.FromConfiguration(configuration))
            .AddSingleton(GrinchSettings.FromConfiguration(configuration))
            .AddSingleton(TraduccionSettings.FromConfiguration(configuration))
            .AddSingleton(DespedidaSettings.FromConfiguration(configuration))
            .AddSingleton(StarboardSettings.FromConfiguration(configuration))
            .AddSingleton(ImagenesSettings.FromConfiguration(configuration))
            .AddSingleton(EnlacesSettings.FromConfiguration(configuration))
            .AddSingleton(GatewaySettings.FromConfiguration(configuration))
            .AddSingleton(VinculacionAnilistSettings.FromConfiguration(configuration));

#if !DEBUG
        // El backup solo existe en el bot desplegado; en debug no se exige la ruta.
        services.AddSingleton(BackupsSettings.FromConfiguration(configuration));
#endif

        return services;
    }
}
